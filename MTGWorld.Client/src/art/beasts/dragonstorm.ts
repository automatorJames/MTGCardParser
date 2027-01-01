import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, orb, sink, WHITE } from './tools.ts'

type At = [number, number]
type Knot = [number, number, number]
type Ink = (s: number, u: number, l: number, t: number, x: number, y: number) => RGB

/** A smooth line through the knots, a point for about every half pixel. */
const trail = (knots: Knot[]): Knot[] => {
  const out: Knot[] = []
  for (let i = 0; i + 1 < knots.length; i++) {
    const a = knots[i - 1] ?? knots[i], b = knots[i], c = knots[i + 1], d = knots[i + 2] ?? c, n = Math.max(2, Math.ceil(Math.hypot(c[0] - b[0], c[1] - b[1]) * 1.6))
    const at = (k: 0 | 1 | 2, t: number) => 0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t * t * t)
    for (let j = 0; j < n; j++) out.push([at(0, j / n), at(1, j / n), Math.max(0.5, at(2, j / n))])
  }
  out.push(knots[knots.length - 1])
  return out
}
/** Something round and long along the knots. Its ink is told how far along it is in pixels, how far across from -1 to 1 (below is 1 where it runs to the right), how far from the light, and how far along from 0 to 1. */
const tube = (p: Pixels, knots: Knot[], ink: Ink) => {
  const path = trail(knots), near = new Map<number, [number, number, number, number, number]>()
  let s = 0
  path.forEach(([cx, cy, r], i) => {
    const a = path[Math.max(0, i - 1)], b = path[Math.min(path.length - 1, i + 1)], long = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, tx = (b[0] - a[0]) / long, ty = (b[1] - a[1]) / long
    if (i) s += Math.hypot(cx - a[0], cy - a[1])
    for (let y = Math.floor(cy - r); y <= cy + r; y++) for (let x = Math.floor(cx - r); x <= cx + r; x++) {
      const dx = x + 0.5 - cx, dy = y + 0.5 - cy, d = Math.hypot(dx, dy)
      if (d > Math.max(r, 0.75) || x < 0 || x >= p.w) continue
      const k = y * p.w + x, old = near.get(k)
      if (!old || d / r < old[0]) near.set(k, [d / r, s, (tx * dy - ty * dx) / r, (dx * 0.5 + dy * 0.85) / r, i / (path.length - 1)])
    }
  })
  for (const [k, [, along, u, l, t]] of near) { const x = k % p.w, y = Math.floor(k / p.w); p.set(x, y, ink(along + 2.5, u, l, t, x, y)) }
}
const tone = (f: RGB, l: number) => (l < -0.42 ? lit(f, 1.22) : l > 0.45 ? lit(f, 0.7) : f)
/** Small scales in rows. */
const scaly = (f: RGB, mark = lit(f, 0.66)): Ink => (_s, _u, l, _t, x, y) => ((x + (y >> 1) * 2) % 4 === 0 && y % 2 === 0 ? mark : tone(f, l))
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** Painted the other way round: the back of what stands as it does from the front. */
const turned = (p: Pixels, draw: (q: Pixels) => void) => { const q = new Pixels(p.w, p.h); draw(q); p.data.set(q.mirror().data) }
/** Points swung about a shoulder, by degrees. */
const swing = <T extends number[]>(pts: T[], [cx, cy]: At, deg: number): T[] => { const a = deg * Math.PI / 180, c = Math.cos(a), s = Math.sin(a); return pts.map(([x, y, ...r]) => [cx + (x - cx) * c - (y - cy) * s, cy + (x - cx) * s + (y - cy) * c, ...r] as T) }
const wave = (step: number, i: number) => Math.sin((step + i) * Math.PI / 2)
/** Light in the shape of a skin: bands of color from one point outward, each speckled into the next. */
const veil = (from: At, far: number, tones: RGB[]): Fill => (x, y) => { const k = Math.hypot(x - from[0], y - from[1]) / far * tones.length + ((x + y) % 2 ? 0.16 : -0.16); return tones[Math.max(0, Math.min(tones.length - 1, Math.floor(k)))] }
const claws = (p: Pixels, x: number, y: number, f: RGB, n = 3, gap = 3) => { for (let i = 0; i < n; i++) p.rect(x + i * gap, y, 1, 2, f) }
const shard = (p: Pixels, x: number, y: number, w: number, h: number, f: RGB) => p.poly([[x, y - h], [x + w, y], [x, y + h], [x - w, y]], u => (u < x ? lit(f, 1.5) : f))

const MOSS = hex('#8a963a'), FERN = hex('#5f6c2c'), STONE = hex('#87938a'), AQUA = hex('#6fdcd6'), SONG = hex('#c9fff2'), DEEP = hex('#3fa9b8')
/** Ureni's back is all plates of moss and stone, and where there are none the light shows. */
const plated = (way: number, bare = 0.15): Ink => (s, u, l) => (u * way > bare ? (l > 0.5 ? AQUA : Math.floor(s) % 5 === 0 ? AQUA : SONG) : Math.floor(s) % 6 === 0 ? DEEP : Math.floor(s) % 6 === 1 ? lit(MOSS, 1.3) : tone(u * way < -0.45 ? MOSS : STONE, l))
const ureniWing = (p: Pixels, rim: At[], arm: Knot[], f = 1) => {
  before(p, q => {
    q.poly(rim, veil([arm[0][0], arm[0][1]], 50, [lit(SONG, f), lit(SONG, f), lit(hex('#9cf0e6'), f), lit(AQUA, f), lit(hex('#62c4dc'), f)]))
    const [wx, wy] = arm[1]; for (const i of [3, 5, 7, 9]) if (rim[i]) { const [x, y] = rim[i]; q.line(wx, wy, wx + (x - wx) * 0.86, wy + (y - wy) * 0.86, lit(hex('#eafffa'), f)) }
  })
  before(p, q => tube(q, arm, (s, u, l, t, x, y) => lit(t > 0.62 ? mix(STONE, AQUA, 0.5) : scaly(STONE, FERN)(s, u, l, t, x, y), f)))
}
const ureniLimb = (p: Pixels, knots: Knot[], f = 1) => before(p, q => {
  tube(q, knots, (s, _u, l) => lit(Math.floor(s) % 5 === 0 ? FERN : tone(s < 8 ? MOSS : STONE, l), f))
  const [x, y] = knots[knots.length - 1]; q.ellipse(x + 1, y + 1, 3.6, 2, lit(STONE, f)); for (const u of [-2, 1, 4]) { q.rect(x + u, y + 1, 1, 3, INK) }
})

const AMBERS = [hex('#ffe9b0'), hex('#ffd588'), hex('#fdc066'), hex('#f0a24a')], TAR = hex('#33384c'), CHALK = hex('#f3efe6'), HONEY = hex('#ffc566'), RUSTY = hex('#d98436')
const betorArm = scaly(TAR, hex('#5b6480'))
/** One of Betor's wings: light, from a black arm with a hook at its bend. */
const betorWing = (p: Pixels, rim: At[], arm: Knot[], hook: At, f = 1) => {
  before(p, q => { q.poly(rim, veil([arm[0][0], arm[0][1]], 52, AMBERS.map(c => lit(c, f)))); const [x, y] = arm[2]; for (const i of [5, 7, 9]) if (rim[i]) q.line(x, y, x + (rim[i][0] - x) * 0.9, y + (rim[i][1] - y) * 0.9, lit(hex('#fff3cc'), f)) })
  before(p, q => { tube(q, arm, (s, u, l, t, x, y) => lit(betorArm(s, u, l, t, x, y), f)); const [x, y] = arm[2]; q.line(x, y, x + hook[0], y + hook[1] * 0.5, TAR, 2); q.line(x + hook[0], y + hook[1] * 0.5, x + hook[0] * 0.6, y + hook[1], hex('#8b93a8'), 1) })
}
/** A black leg with a white edge to its scales. */
const betorLeg = (p: Pixels, knots: Knot[], foot: number, edge: number, f = 1) => before(p, q => {
  tube(q, knots, (s, u, l, t, x, y) => lit(u * edge > 0.5 ? (Math.floor(s) % 3 ? CHALK : TAR) : betorArm(s, u, l, t, x, y), f))
  const [x] = knots[knots.length - 1]; q.poly([[x - 4, foot - 4], [x + 4, foot - 4], [x + 6, foot], [x - 6, foot]], lit(TAR, f)); claws(q, x - 5, foot - 1, CHALK, 4)
})

const ICE = hex('#a9d2ee'), RIME = hex('#e6f4ff'), BLOOD = hex('#9c2430'), PLATE = hex('#6d6a7c'), SHADE = hex('#7ba4d0'), ROSE = hex('#f4b6b4')
const icy: Ink = (s, u, l) => (Math.floor(s) % 4 === 0 ? SHADE : u > 0.3 ? tone(RIME, l) : tone(ICE, l))
const ribbon = (p: Pixels, pts: At[], f: RGB, wide = 1.2) => tube(p, pts.map(([x, y], i) => [x, y, i === pts.length - 1 ? 0.6 : wide] as Knot), (_s, u) => (u > 0.25 ? lit(f, 0.78) : f))
/** Shiko's wing: red at the arm, flecked into white, each feather pointing its own way. */
const shikoWing = (p: Pixels, arm: Knot[], n: number, aim: (t: number) => At, f = 1) => {
  const path = trail(arm)
  before(p, q => {
    for (let i = 0; i < n; i++) {
      const t = i / (n - 1), [x, y] = path[Math.round(t * (path.length - 1))], [way, long] = aim(t), a = way * Math.PI / 180, u = Math.cos(a) * long, v = Math.sin(a) * long
      tube(q, [[x, y, 1.8], [x + u * 0.6, y + v * 0.6, 2.7], [x + u, y + v, 0.8]], (s, c, _l, k, X, Y) => lit(k < 0.3 ? (Math.floor(s) % 4 === 0 ? lit(BLOOD, 0.7) : BLOOD) : ((X * 7 + Y * 13 + (X * Y) % 5) % 11) / 11 < 1.15 - k * 1.7 ? BLOOD : c > 0.3 ? hex('#a9bfe0') : hex('#f4f4fb'), f))
    }
    tube(q, arm, (s, _u, l) => lit(Math.floor(s) % 4 === 0 ? lit(BLOOD, 0.66) : tone(hex('#b73440'), l), f))
  })
}

const NAVY = hex('#27486a'), MINT = hex('#7cecc0'), FOAM = hex('#d3ffe8'), JADE = hex('#3fae94')
/** Teval's wing: a long thin blade, dark scales at the arm that thin out into mint. `way` is the side that trails. */
const tevalWing = (p: Pixels, knots: Knot[], way: number, f = 1) => before(p, q => {
  const path = trail(knots)
  for (let i = 4; i < path.length - 15; i += 9) { const [x, y, r] = path[i], [a, b] = path[i + 14], n = Math.hypot(a - x, b - y) || 1, u = -(b - y) / n * way, v = (a - x) / n * way; q.poly([[x, y], [x + u * (r + 3) + (a - x), y + v * (r + 3) + (b - y)], [a, b]], lit(hex('#5fd0a8'), f)) }
  tube(q, knots, (_s, u, l, t, x, y) => { const k = t * 1.05 + Math.max(0, u * way) * 0.45, d = ((x * 3 + y * 5) % 8) / 8 * 0.42; return lit(k + d < 0.78 ? ((x + (y >> 1) * 2) % 4 === 0 && y % 2 === 0 ? hex('#4c86a0') : tone(NAVY, l)) : u * way < -0.55 ? FOAM : t > 0.86 ? FOAM : MINT, f) })
})
const tevalSkin: Ink = (s, u, l) => (u > 0.35 ? (Math.floor(s) % 3 === 0 ? JADE : MINT) : Math.floor(s) % 4 === 0 ? MINT : tone(NAVY, l))
/** A frill of thin spines with skin between them, along a line. */
const frill = (p: Pixels, pts: [number, number, number, number][]) => before(p, q => {
  const rim: At[] = []; pts.forEach(([x, y, u, v], i) => { rim.push([x + u, y + v]); const n = pts[i + 1]; if (n) rim.push([(x + n[0]) / 2 + (u + n[2]) * 0.34, (y + n[1]) / 2 + (v + n[3]) * 0.34]) })
  q.poly([...rim, ...pts.map(([x, y]) => [x, y] as At).reverse()], (x, y) => ((x + y) % 7 < 2 ? hex('#a9f7d6') : MINT)); for (const [x, y, u, v] of pts) q.line(x, y, x + u, y + v, JADE)
})
const splash = (p: Pixels, x: number, foot: number, step: number) => {
  p.ellipse(x, foot - 1, 9 + step % 2 * 2, 2, hex('#8fd8d0')); p.rect(x - 5, foot - 2, 10, 1, WHITE)
  for (let i = 0; i < 7; i++) { const a = (i - 3) * 2.6, h = 4 + ((i * 5 + step * 3) % 8); p.line(x + a * 0.7, foot - 2, x + a * 1.25, foot - 2 - h, i % 2 ? WHITE : FOAM, i % 3 ? 1 : 2) }
}

const ORC = hex('#a9c4c2'), BRUISE = hex('#6d8c92'), GARNET = hex('#9b2434'), LEATHER = hex('#4b2b34'), TIN = hex('#9aa0a6'), VIOLET = hex('#6a3bb0'), BOOT = hex('#47303a')
const arc = (p: Pixels, pts: At[], wide = 1) => {
  for (let i = 0; i + 1 < pts.length; i++) p.line(pts[i][0] - 1, pts[i][1], pts[i + 1][0] - 1, pts[i + 1][1], hex('#b45cff'), wide + 2)
  for (let i = 0; i + 1 < pts.length; i++) p.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], hex('#fdf0ff'), wide)
}
/** Where the hand with the sword is, and how far along and up the blade goes. */
const zurgoGrip = (view: string, step: number): At => (view === 'side' ? [74, 41 - legs(step)] : [79, 39 + legs(step)])
const ZURGO_W = 124

export const DRAGONSTORM = {
  /** It sings as it flies: head thrown up and the mouth full of light, a long mossy crest sweeping back with a ring on the brow, plates of moss and stone over a body of pale green light, and two great gauzy wings of it held high. */
  ureniTheSongUnending: { w: 104, h: 84, body: 42, flies: true, glow: 0.15, paint(p, view, step) {
    const b = [0, -9, -3, 3][step % 4], s = legs(step), o = step % 2
    const head = (p: Pixels, x: number, y: number) => {
      before(p, q => {
        q.poly([[x + 1, y + 1], [x + 15, y - 9], [x + 13, y + 7 + o], [x + 3, y + 5]], u => (u < x + 4 ? hex('#2a7f90') : u < x + 7 ? AQUA : u < x + 10 ? SONG : WHITE))
        q.poly([[x - 5, y + 2], [x + 3, y + 4], [x + 10, y + 7 + o], [x + 13, y + 6 + o], [x + 13, y + 9 + o], [x + 8, y + 11 + o], [x - 2, y + 8]], (_, v) => (v > y + 7 ? FERN : STONE))
        q.poly([[x - 6, y - 3], [x + 2, y - 7], [x + 14, y - 13], [x + 17, y - 12], [x + 16, y - 8], [x + 5, y], [x - 4, y + 4]], (u, v) => (v < y - 7 + (x + 6 - u) * 0.5 ? MOSS : STONE)); q.rect(x + 13, y - 12, 2, 1, INK)
        q.rect(x + 5, y - 5, 3, 2, WHITE); q.set(x + 7, y - 5, INK); for (const [u, v] of [[9, -2], [12, -5]]) q.rect(x + u, y + v, 1, 2, WHITE); q.rect(x + 9, y + 5 + o, 1, 2, WHITE)
      })
      before(p, q => { tube(q, [[x + 7, y - 8, 2], [x, y - 9, 4.2], [x - 9, y - 7, 4.2], [x - 18, y, 2.6], [x - 23, y + 7, 1]], (_s, u, l) => (u > 0.45 ? SONG : tone(MOSS, l))); q.ellipse(x, y - 9, 2.6, 2.6, SONG); q.ellipse(x, y - 9, 1.3, 1.3, FERN) })
    }
    if (view === 'side') {
      const far: At = [60, 42], near: At = [50, 44]
      ureniWing(p, swing<At>([[62, 42], [64, 20], [60, 4], [50, 8], [50, 13], [41, 14], [44, 20], [36, 26], [44, 30], [44, 42]], far, b * 0.7 + 4), swing<Knot>([[60, 42, 3], [64, 20, 2], [60, 5, 1]], far, b * 0.7 + 4), 0.78)
      ureniLimb(p, [[42, 52, 4], [37, 62, 3.4], [41 + s, 72, 2.2]], 0.75); ureniLimb(p, [[64, 46, 3.6], [70, 55, 3], [76 - s, 60, 2]], 0.75)
      before(p, q => tube(q, [[4, 74 - s * 2, 0.8], [13, 76 + s, 1.8], [24, 68 + s, 3], [34, 58, 5.6], [46, 50, 8.6], [58, 45, 8.6], [68, 36, 5.6], [73, 27, 4.6], [78, 20, 4.4]], (q1, u, l, t) => (t < 0.13 ? SONG : plated(1, 0.1)(q1, u, l, t, 0, 0))))
      ureniLimb(p, [[38, 56, 5], [32, 65, 4], [34 - s, 76, 2.4]]); ureniLimb(p, [[59, 48, 5], [63, 59, 3.8], [71 + s, 66, 2.4]])
      ureniWing(p, swing<At>([[52, 46], [42, 18], [30, 4], [15, 5], [18, 11], [5, 15], [11, 21], [3, 30], [12, 32], [8, 42], [20, 41], [24, 50], [40, 50]], near, b), swing<Knot>([[51, 45, 3.6], [42, 18, 2.4], [30, 4, 1]], near, b))
      head(p, 82, 18 + o)
      return
    }
    const back = view === 'back', cx = 52
    const draw = (p: Pixels) => {
      const wing = (d: number) => { const M = <T extends number[]>(a: T[]) => a.map(([x, ...r]) => [cx + d * x, ...r] as T), root: At = [cx + d * 7, 40]
        ureniWing(p, swing(M<At>([[7, 40], [18, 18], [28, 3], [38, 6], [38, 12], [47, 14], [43, 20], [49, 29], [41, 32], [42, 42], [32, 42], [26, 50], [10, 50]]), root, b * d * -0.7), swing(M<Knot>([[7, 41, 3.8], [18, 18, 2.6], [28, 4, 1]]), root, b * d * -0.7), d > 0 ? 0.9 : 1) }
      const tail = () => before(p, q => tube(q, [[54, 62, 5], [64, 70, 3.8], [76, 70 + s, 2.8], [86, 63 + s, 1.8], [91, 56 - s * 2, 0.8]], (a, u, l, t) => (t > 0.85 ? SONG : plated(back ? 1 : -1, 0.3)(a, u, l, t, 0, 0))))
      if (!back) { tail(); wing(-1); wing(1) }
      for (const d of [-1, 1]) ureniLimb(p, [[cx + d * 7, 58, 4.6], [cx + d * 11, 68, 3.6], [cx + d * 9 - 1, 77 - (s * d > 0 ? 2 : 0), 2.2]], d > 0 ? 0.85 : 1)
      before(p, q => { q.ellipse(cx, 52, 11.5, 12.5, (x, y) => { const k = Math.abs(x + 0.5 - cx); return back ? (y % 6 === 0 ? SONG : k < 3 ? lit(MOSS, 1.2) : x > cx + 6 ? lit(STONE, 0.75) : k > 7 ? STONE : MOSS) : k > 8 ? (x > cx ? lit(STONE, 0.75) : STONE) : y % 5 === 0 ? AQUA : k > 5 ? hex('#9cf0e6') : SONG }) })
      if (!back) for (const d of [-1, 1]) { ureniLimb(p, [[cx + d * 10, 44, 5], [cx + d * 18, 52, 3.6], [cx + d * 15 - 1, 61 + s * d, 2.2]], d > 0 ? 0.85 : 1); }
      else { wing(-1); wing(1); tail() }
      before(p, q => tube(q, back ? [[cx, 47, 7], [cx + 1, 36, 5.6], [cx, 24, 5]] : [[cx, 47, 7], [cx - 3, 37, 5.4], [cx + 2, 26, 4.8], [cx + 5, 21, 4.4]], (a, u, l) => (back ? (Math.floor(a) % 5 === 0 ? AQUA : tone(MOSS, l)) : Math.abs(u) > 0.62 ? tone(STONE, l) : Math.floor(a) % 5 === 0 ? AQUA : SONG)))
      const y = 16 + o
      if (back) { before(p, q => { q.ellipse(cx, y, 7, 7, (x, v) => (x > cx + 3 ? FERN : v < y - 3 ? lit(MOSS, 1.2) : MOSS)); tube(q, [[cx, y - 5, 4.6], [cx, y + 5, 4.4], [cx, y + 16, 1.6]], (_a, u, l) => (Math.abs(u) > 0.7 ? SONG : tone(MOSS, l))) }); return }
      head(p, cx + 7, y + 3)
    }
    if (back) turned(p, draw); else draw(p)
  }, spark(p, view, step) {
    // The song itself, ring after ring.
    if (view !== 'back') for (let i = 0; i < 2; i++) { const r = 5 + ((step + i * 2) % 4) * 2.2; for (let a = -1; a <= 0.5; a += 0.12) { const x = (view === 'side' ? 91 : 68) + Math.cos(a) * r, y = (view === 'side' ? 16 : 19) + Math.sin(a) * r; if (!p.solid(x, y) && x < 103) p.set(x, y, r > 10 ? AQUA : SONG) } }
    for (let i = 0; i < 6; i++) { const x = (i * 37 + 11) % 96 + 4, y = 78 - ((i * 23 + step * 6) % 40); if (!p.solid(x, y)) p.set(x, y, i % 2 ? SONG : AQUA) }
  } },

  /** Planted on four black legs under wings as wide as a house, all of amber light; a narrow black face with a white blaze, a crown of four great blades, and a burning halo with splinters of stone afloat in it. */
  betorKinToAll: { w: 120, h: 74, body: 42, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), b = [0, 3, 0, -3][step % 4], foot = 72
    const halo = (x: number, y: number) => { for (let i = 0; i < 9; i++) { const a = Math.PI * (1.08 + i * 0.105), r = 21 + (i * 2 + step) % 3 * 2; p.line(x + Math.cos(a) * 6, y + Math.sin(a) * 6, x + Math.cos(a) * r, y + Math.sin(a) * r * 0.78, i % 2 ? HONEY : RUSTY, 3); p.line(x + Math.cos(a) * 6, y + Math.sin(a) * 6, x + Math.cos(a) * r * 0.8, y + Math.sin(a) * r * 0.62, hex('#ffe9b0'), 1) } }
    const blade = (q: Pixels, pts: At[], stripe: [number, number, number, number], face: boolean) => before(q, z => { const m = pts[0][0]; z.poly(pts, x => (x < m ? lit(TAR, 1.25) : TAR)); if (face) { const [x, y, u, v] = stripe; z.line(x, y, u, v, CHALK, 2) } })
    if (view === 'side') {
      const far: At = [70, 36], near: At = [60, 38]
      betorWing(p, swing<At>([[70, 36], [68, 14], [62, 6], [34, 3], [30, 20], [34, 32], [42, 24], [50, 34], [56, 28], [62, 42]], far, b - 5), swing<Knot>([[70, 36, 3], [68, 22, 2.4], [63, 7, 2], [34, 3, 1]], far, b - 5), [5, 6], 0.76)
      betorLeg(p, [[41, 52, 5], [37 - s * 3, 60, 4], [40 - s * 4, 68 - (s < 0 ? 1 : 0), 3]], foot - (s < 0 ? 2 : 0), 1, 0.7); betorLeg(p, [[77, 46, 5], [80 + s * 3, 57, 4], [80 + s * 5, 68, 3]], foot - (s > 0 ? 2 : 0), 1, 0.7)
      before(p, q => tube(q, [[4, 62 - s * 2, 0.8], [14, 64 + s, 2], [26, 58, 3.6], [38, 50 + d, 7.5], [54, 48 + d, 8], [68, 44 + d, 8.5], [78, 36 + d, 6], [86, 29 + d, 4.6]], (a, u, l, t, x, y) => (u > (t < 0.3 ? 0.5 : 0) ? (Math.floor(a) % 5 === 0 ? RUSTY : tone(HONEY, l)) : u < -0.65 && Math.floor(a) % 4 < 2 ? HONEY : betorArm(a, u, l, t, x, y))))
      betorLeg(p, [[39, 52 + d, 6.6], [33 + s * 3, 61, 4.6], [35 + s * 4, 68 - (s > 0 ? 1 : 0), 3.4]], foot - (s > 0 ? 2 : 0), 1); betorLeg(p, [[69, 47 + d, 6.4], [71 - s * 3, 58, 4.6], [70 - s * 5, 68, 3.6]], foot - (s < 0 ? 2 : 0), 1)
      betorWing(p, swing<At>([[61, 40], [52, 16], [46, 10], [18, 8], [5, 13], [7, 30], [5, 44], [16, 34], [25, 46], [34, 36], [44, 48], [52, 42]], near, b), swing<Knot>([[61, 40, 4], [54, 26, 3], [46, 11, 2.4], [18, 8, 1]], near, b), [6, 7])
      const x = 90, y = 27 + d; halo(x - 2, y - 2)
      before(p, q => { blade(q, [[x - 4, y + 2], [x - 17, y + 5], [x - 21, y + 1], [x - 5, y - 4]], [x - 7, y, x - 15, y + 2], true); blade(q, [[x - 2, y - 2], [x - 13, y - 13], [x - 14, y - 20], [x + 2, y - 7]], [x - 3, y - 6, x - 9, y - 13], true); blade(q, [[x + 2, y - 4], [x - 2, y - 17], [x + 1, y - 23], [x + 7, y - 6]], [x + 3, y - 8, x + 1, y - 16], true)
        q.poly([[x - 5, y - 5], [x + 5, y - 6], [x + 13, y + 1], [x + 17, y + 8], [x + 15, y + 11], [x + 9, y + 7], [x + 2, y + 7], [x - 5, y + 5]], (_, v) => (v < y - 1 ? lit(TAR, 1.25) : TAR)); q.line(x + 2, y - 4, x + 12, y + 2, CHALK, 2); q.poly([[x + 1, y + 7], [x + 8, y + 8], [x + 13, y + 13], [x + 8, y + 13], [x - 1, y + 10]], lit(TAR, 0.8)); q.rect(x + 3, y + 1, 4, 2, hex('#ffb13c')); q.rect(x + 5, y + 1, 1, 2, INK); q.set(x + 15, y + 7, CHALK)
      })
      shard(p, 72, 12 + wave(step, 0), 2, 4, TAR); shard(p, 104, 10 + wave(step, 2), 2.5, 3.5, TAR); shard(p, 110, 22 + wave(step, 1), 2, 3, TAR)
      return
    }
    const back = view === 'back', cx = 60
    const draw = (on: Pixels) => {
      const was = p; p = on
      const wing = (k: number) => { const M = <T extends number[]>(a: T[]) => a.map(([x, ...r]) => [cx + k * x, ...r] as T), root: At = [cx + k * 10, 38]
        betorWing(p, swing(M<At>([[10, 40], [26, 36], [33, 12], [50, 5], [57, 10], [56, 30], [52, 52], [46, 38], [37, 50], [30, 41], [22, 50], [12, 52]]), root, b * k), swing(M<Knot>([[10, 40, 3.6], [24, 36, 3.2], [33, 12, 2.6], [50, 5, 1.2]]), root, b * k), [-k * 5, 9], k > 0 ? 0.93 : 1) }
      const tail = () => before(p, q => tube(q, [[56, 54, 6], [45, 62, 4.6], [33, 67 + s, 3], [21, 66 - s, 1.8], [13, 61 - s, 0.8]], (a, u, l, t, x, y) => (u * (back ? 1 : 1) > 0.55 ? HONEY : betorArm(a, u, l, t, x, y))))
      if (!back) { tail(); wing(-1); wing(1) }
      for (const k of [-1, 1]) betorLeg(p, [[cx + k * 8, 54, 5], [cx + k * 11, 62, 4], [cx + k * 10, 67 - (s * k < 0 ? 2 : 0), 3]], foot - (back ? 0 : 3) - (s * k < 0 ? 2 : 0), k, back ? 1 : 0.7)
      before(p, q => q.ellipse(cx, 46 + d, 10.5, 14, (x, y) => { const u = Math.abs(x + 0.5 - cx); return back ? (u < 2 && y % 5 < 3 ? HONEY : (x + (y >> 1) * 2) % 4 === 0 && y % 2 === 0 ? hex('#5b6480') : x > cx + 5 ? lit(TAR, 0.75) : TAR) : (y - Math.floor(u / 2)) % 6 === 0 ? RUSTY : u > 6 ? hex('#f0a24a') : u > 3 ? HONEY : hex('#ffe09a') }))
      if (back) { wing(-1); wing(1); tail() }
      else for (const k of [-1, 1]) betorLeg(p, [[cx + k * 12, 38 + d, 6], [cx + k * 18, 52, 5], [cx + k * 16, 66 - (s * k > 0 ? 2 : 0), 3.8]], foot - (s * k > 0 ? 3 : 0), -k, k > 0 ? 0.88 : 1)
      const y = 26 + d; halo(cx, y - 2)
      for (const k of [-1, 1]) { blade(p, [[cx + k * 3, y + 2], [cx + k * 12, y + 3], [cx + k * 22, y - 5], [cx + k * 6, y - 6]], [cx + k * 7, y - 2, cx + k * 15, y - 2], !back); blade(p, [[cx + k * 2, y - 2], [cx + k * 9, y - 5], [cx + k * 12, y - 15], [cx + k * 8, y - 23], [cx + k * 2, y - 11]], [cx + k * 5, y - 6, cx + k * 8, y - 16], !back) }
      before(p, q => {
        if (back) { q.poly([[cx - 3, y - 8], [cx + 3, y - 8], [cx + 7, y - 3], [cx + 7, y + 4], [cx + 4, y + 14], [cx - 4, y + 14], [cx - 7, y + 4], [cx - 7, y - 3]], x => (x > cx + 2 ? lit(TAR, 0.8) : TAR)); for (let v = -3; v < 13; v += 4) q.rect(cx - 1, y + v, 2, 2, HONEY); return }
        q.poly([[cx - 6, y - 6], [cx + 6, y - 6], [cx + 8, y], [cx + 5, y + 7], [cx + 2, y + 14], [cx, y + 16], [cx - 2, y + 14], [cx - 5, y + 7], [cx - 8, y]], x => (x > cx + 3 ? lit(TAR, 0.8) : x < cx - 4 ? lit(TAR, 1.25) : TAR))
        q.poly([[cx - 2, y - 6], [cx + 2, y - 6], [cx + 1, y + 7], [cx - 1, y + 7]], CHALK); for (const k of [-1, 1]) { q.line(cx + k * 4 - (k > 0 ? 1 : 0), y - 5, cx + k * 2, y - 1, CHALK); q.rect(cx + (k < 0 ? -6 : 3), y + 1, 3, 2, hex('#ffb13c')); q.set(cx + (k < 0 ? -4 : 3), y + 2, INK); q.set(cx + (k < 0 ? -6 : 5), y, INK); q.rect(cx + (k < 0 ? -4 : 2), y, 2, 1, INK); q.set(cx + k * 3, y + 9, CHALK) }
      })
      for (const [x, v, i] of [[-24, -14, 0], [-17, -20, 2], [0, -20, 1], [18, -19, 3], [25, -12, 0]]) shard(p, cx + x, y + v + wave(step, i), 2.2, i === 1 ? 4 : 3, TAR)
      p = was
    }
    if (back) turned(p, draw); else draw(p)
  }, spark(p, _view, step) { for (let i = 0; i < 9; i++) { const x = (i * 29 + 7) % 112 + 4, y = 70 - ((i * 17 + step * 7) % 30); if (!p.solid(x, y)) { p.set(x, y, HONEY); p.set(x, y - 1, hex('#ffe9b0')) } } } },

  /** Seated as upright as a statue, chin up and grey armor on its breast: ice-blue scales, a tail curled about its feet, a white mane in the wind, wings red at the shoulder that pale into white, and long silk ribbons streaming from it all. */
  shikoParagonOfTheWay: { w: 112, h: 88, body: 43, paint(p, view, step) {
    const s = legs(step), d = sink(step), b = [0, 4, 0, -4][step % 4], foot = 86, W = (i: number) => wave(step, i) * 2
    const foreleg = (x: number, y: number, k: number, up: number, f = 1) => before(p, q => { tube(q, [[x, y, 4.6], [x + 1, y + 12, 3.4], [x + k, foot - 5 - up, 2.8]], (a, u, l, t, X, Y) => lit(icy(a, u, l, t, X, Y), f)); q.poly([[x + k - 4, foot - 5 - up], [x + k + 4, foot - 5 - up], [x + k + 6, foot - up - 1], [x + k - 5, foot - up - 1]], lit(RIME, f)); for (const u of [-4, -1, 2, 5]) q.rect(x + k + u, foot - 2 - up, 1, 2, SHADE) })
    const spikes = (q: Pixels, pts: [number, number, number, number][]) => { for (const [x, y, u, v] of pts) q.poly([[x - 2, y], [x + u, y + v], [x + 2, y + 1]], SHADE) }
    /** The head, looking up and to the right, with its mane and whiskers. */
    const head = (x: number, y: number, face: boolean) => {
      for (let i = 0; i < 7; i++) before(p, q => ribbon(q, [[x - 1, y - 5 + i * 2], [x - 9, y - 8 + i * 3 + W(i) * 0.5], [x - 18, y - 7 + i * 4.4 + W(i + 1)], [x - 25 + i * 2, y - 11 + i * 6 + W(i + 2)]], i % 2 ? hex('#dfe9fa') : WHITE, 1.8))
      before(p, q => { q.poly([[x - 2, y - 5], [x - 3, y - 15], [x + 3, y - 10], [x + 4, y - 5]], (u, v) => (v < y - 11 ? BLOOD : u < x ? RIME : ICE)); q.poly([[x - 5, y - 5], [x - 11, y - 12], [x - 1, y - 7]], ICE)
        orb(q, x, y, 5.6, 5.4, RIME); if (!face) { q.poly([[x - 5, y - 4], [x + 5, y - 4], [x + 3, y + 10], [x, y + 13], [x - 4, y + 9]], u => ((u - x + 20) % 3 === 0 ? hex('#c4d6ee') : WHITE)); return }
        q.poly([[x + 1, y - 5], [x + 7, y - 4], [x + 15, y - 3], [x + 16, y], [x + 8, y + 3], [x + 1, y + 5]], (_, v) => (v < y ? RIME : ICE)); q.poly([[x, y + 5], [x + 8, y + 3], [x + 13, y + 2], [x + 10, y + 6], [x + 3, y + 8]], SHADE); q.line(x + 5, y + 4, x + 14, y + 1, PLATE); q.rect(x + 14, y - 2, 1, 1, INK)
        q.rect(x + 1, y - 2, 6, 2, hex('#ff5ad0')); q.rect(x + 4, y - 2, 2, 2, WHITE); q.line(x + 1, y - 4, x + 8, y - 3, PLATE)
      })
      if (face) { before(p, q => ribbon(q, [[x + 13, y - 2], [x + 18, y - 6], [x + 22, y - 4 + W(0) * 0.5], [x + 27, y - 9 + W(1) * 0.5]], WHITE)); before(p, q => ribbon(q, [[x + 9, y + 5], [x + 13, y + 10], [x + 11, y + 15 + W(2) * 0.5], [x + 15, y + 20 + W(3) * 0.5]], WHITE)) }
    }
    const breast = (q: Pixels, x: number, y: number, back: boolean) => { q.poly([[x - 10, y - 9], [x - 4, y - 12], [x + 6, y - 12], [x + 11, y - 8], [x + 9, y + 3], [x, y + 11], [x - 8, y + 3]], (u, v) => (v < y - 9 ? lit(PLATE, 1.35) : u > x + 4 ? lit(PLATE, 0.72) : u < x - 4 ? lit(PLATE, 1.2) : PLATE)); q.line(x - 8, y - 3, x, y + 3, BLOOD); q.line(x, y + 3, x + 9, y - 4, BLOOD); if (back) q.line(x, y - 11, x, y + 9, INK); else { q.line(x + 1, y - 10, x + 1, y + 1, lit(PLATE, 0.55)); q.line(x - 9, y - 7, x, y - 2, lit(PLATE, 1.5)); q.line(x + 2, y - 2, x + 9, y - 7, lit(PLATE, 1.5)); q.line(x - 5, y + 4, x, y + 8, lit(PLATE, 1.5)) } }
    if (view === 'side') {
      shikoWing(p, swing<Knot>([[66, 50, 3.4], [77, 38, 3.2], [92, 36, 1.6]], [66, 50], -b * 0.6), 10, t => [98 - t * 62, 15 + t], 0.8)
      foreleg(70, 58, s * 5 + 3, s > 0 ? 2 : 0, 0.74)
      before(p, q => { tube(q, [[30, 76, 5.5], [20, 82, 3.6], [10, 78 - s, 2.6], [8, 69 - s * 2, 1.8], [14, 66 - s * 2, 1]], icy) })
      before(p, q => { spikes(q, [[30, 64, -5, -5], [36, 57, -5, -6], [43, 51, -5, -6], [49, 46, -4, -6]]); tube(q, [[34, 73, 8.5], [43, 65, 10], [54, 56, 10.5], [62, 48, 9], [67, 37, 5.4], [70, 27, 4.4], [73, 20, 4]], icy) })
      before(p, q => breast(q, 65, 54, false)); foreleg(63, 59, -s * 5, s < 0 ? 2 : 0)
      before(p, q => { orb(q, 39, 71, 9.5, 10, ICE); for (let i = 0; i < 4; i++) q.line(32 + i * 4, 66 + i, 35 + i * 4, 69 + i, SHADE); const l = 42 + s * 2; q.poly([[l - 7, foot - 6], [l + 5, foot - 6], [l + 9, foot - 1], [l - 8, foot - 1]], RIME); for (const u of [0, 3, 6]) q.rect(l + u, foot - 2, 1, 2, SHADE) })
      head(77, 18 + d, true)
      const arm = swing<Knot>([[56, 52, 4.4], [46, 32, 4], [36, 14, 2]], [56, 52], b)
      const ends: At[] = [[34, 64], [26, 54], [18, 44], [14, 30]]
      ends.forEach(([x, y], i) => before(p, q => ribbon(q, [[x + 6, y - 4], [x - 4, y + 4 + W(i)], [x - 11 + i, y + 12 + W(i + 1)], [x - 9 + i, y + 21 + W(i + 2) - i]], i % 2 ? ROSE : WHITE)))
      shikoWing(p, arm, 13, t => [104 + t * 62 + b, 21 + t * 4])
      return
    }
    const back = view === 'back'
    const draw = (on: Pixels) => {
      const was = p; p = on
      const wings = () => {
        const L = swing<Knot>([[46, 50, 4.4], [37, 30, 4.2], [31, 10, 2]], [46, 50], b), R = swing<Knot>([[62, 49, 4], [75, 35, 3.8], [91, 31, 1.8]], [62, 49], -b)
        ;([[30, 58, 0], [22, 50, 1], [14, 38, 2], [12, 24, 3]] as Knot[]).forEach(([x, y, i]) => before(p, q => ribbon(q, [[x + 5, y - 3], [x - 1, y + 6 + W(i)], [x - 7 + i, y + 14 + W(i + 1)], [x - 4, y + 23 + W(i + 2)], [x - 8 + i, y + 29 + W(i + 3)]], i % 2 ? hex('#dfe9fa') : WHITE)))
        ;([[72, 52, 0], [81, 50, 1], [91, 48, 2], [99, 42, 3]] as Knot[]).forEach(([x, y, i]) => before(p, q => ribbon(q, [[x, y - 2], [x + 3, y + 8 + W(i)], [x - 2, y + 17 + W(i + 1)], [x + 3, y + 26 + W(i + 2)]], i % 2 ? ROSE : WHITE)))
        shikoWing(p, L, 13, t => [100 + t * 66, 22 + t * 2]); shikoWing(p, R, 12, t => [96 - t * 62, 18 + t], 0.94)
      }
      if (!back) wings()
      for (const k of [-1, 1]) before(p, q => { orb(q, 54 + k * 11, 74, 8, 8.5, k > 0 ? lit(ICE, 0.86) : ICE); q.poly([[54 + k * 13 - 5, foot - 5], [54 + k * 13 + 5, foot - 5], [54 + k * 13 + 6, foot - 1], [54 + k * 13 - 6, foot - 1]], RIME); claws(q, 54 + k * 13 - 4, foot - 2, SHADE, 4) })
      before(p, q => tube(q, [[54, 74, 10], [54, 60, 11], [54, 48, 9], [56, 36, 5.4], [57, 27, 4.4], [57, 20, 4]], (a, u, l) => (back ? (Math.abs(u) < 0.22 && Math.floor(a) % 5 < 3 ? PLATE : Math.floor(a) % 5 === 0 ? SHADE : tone(ICE, l)) : Math.floor(a) % 4 === 0 ? SHADE : tone(RIME, l))))
      before(p, q => breast(q, 54, 53, back))
      if (!back) { foreleg(49, 60, -2, s > 0 ? 3 : 0); foreleg(59, 60, 2, s < 0 ? 3 : 0, 0.9); before(p, q => { tube(q, [[69, 80, 3.6], [60, 84, 3], [48, 83, 2.6], [40, 79 + s * 0.5, 2], [42, 74 + s, 1.4], [47, 75 + s, 0.9]], icy) }) } else { wings(); before(p, q => { spikes(q, [[54, 68, 3, -5], [54, 76, 3, -5]]); tube(q, [[54, 72, 6], [60, 81, 4.4], [73, 83, 3.2], [85, 80 + s, 2.2], [88, 74 + s, 1.5], [83, 72 + s, 0.9]], icy) }) }
      head(59, 19 + d, !back)
      p = was
    }
    if (back) turned(p, draw); else draw(p)
  } },

  /** Long and thin as an eel and skimming the water, one wingtip in it: dark blue scales all down its back, mint below, wings like two scythes that pale to mint, a small sharp head, and a spiny fin on its tail. */
  tevalArbiterOfVirtue: { w: 124, h: 84, body: 46, flies: true, glow: 0.06, paint(p, view, step) {
    const s = legs(step), b = [0, 7, 2, -7][step % 4], foot = 82
    const eye = hex('#f6ffd0')
    if (view === 'side') {
      const u = wave(step, 0), v = wave(step, 1)
      tevalWing(p, swing<Knot>([[72, 40, 4], [70, 27, 6.4], [60, 15, 5.4], [42, 4, 1]], [72, 40], b * 0.5), -1, 0.8)
      frill(p, [[18, 35 + v, -4, -6], [25, 37 + v, -5, -10], [32, 39 + u, -5, -13], [39, 40, -5, -12], [46, 40, -4, -9], [52, 40, -3, -6]]); frill(p, [[18, 36 + v, -5, 5], [25, 39 + v, -5, 10], [32, 41 + u, -5, 13], [39, 43, -5, 11], [46, 44, -4, 8]])
      before(p, q => tube(q, [[3, 27 - v * 3, 0.7], [11, 31 - v * 2, 1.6], [22, 36 + v, 2.6], [36, 41 + u, 3.6], [52, 42, 5], [68, 42, 6], [80, 39 - u, 4.6], [92, 34 - u, 3.6], [103, 34, 3.4]], tevalSkin))
      for (let i = 0; i < 8; i++) { const x = 72 + i * 4; p.poly([[x, 36 - i * 0.7], [x - 4, 32 - i * 0.7], [x + 3, 36 - i * 0.7]], JADE) }
      before(p, q => { tube(q, [[58, 46, 2.6], [51, 51, 2], [45, 52 + s, 1.2]], tevalSkin); claws(q, 42, 52 + s, INK, 2, 2) })
      splash(p, 45, foot, step)
      tevalWing(p, swing<Knot>([[70, 44, 4.6], [68, 56, 7], [60, 67, 5.8], [45, 78, 1]], [70, 44], -b * 0.5), 1)
      before(p, q => { const x = 106, y = 33
        q.poly([[x - 4, y + 1], [x - 14, y + 3], [x - 11, y + 7], [x - 13, y + 11], [x - 5, y + 9], [x, y + 4]], (a, c) => ((a + c) % 4 ? MINT : JADE))
        for (const [a, c] of [[-13, -7], [-9, -10], [-4, -9]]) q.line(x - 1, y - 2, x + a, y + c, JADE, 2)
        q.poly([[x - 5, y - 2], [x, y - 5], [x + 6, y - 3], [x + 14, y + 3], [x + 14, y + 5], [x + 6, y + 5], [x - 1, y + 5]], (_, c) => (c > y + 2 ? MINT : c < y - 2 ? lit(NAVY, 1.35) : NAVY)); q.line(x + 5, y + 3, x + 13, y + 3, INK); q.rect(x + 2, y - 2, 3, 2, eye); q.set(x + 4, y - 1, INK)
      })
      return
    }
    const back = view === 'back', cx = 62
    const draw = (p: Pixels) => {
      const tail = () => { const v = wave(step, 1) * 1.5
        if (back) { frill(p, [[60, 46, -8, -3], [60, 52, -13, 1], [61 + v * 0.5, 58, -14, 5], [62 + v, 64, -10, 7]]); frill(p, [[66, 46, 8, -3], [66, 52, 13, 1], [65 + v * 0.5, 58, 14, 5], [64 + v, 64, 10, 7]]); before(p, q => tube(q, [[62, 36, 7], [63, 48, 4.6], [62 + v * 0.5, 60, 3], [64 + v, 70, 2], [62 - v, 79, 0.8]], (a, u, l) => (Math.abs(u) < 0.25 && Math.floor(a) % 4 < 2 ? MINT : Math.floor(a) % 4 === 0 ? JADE : tone(NAVY, l)))) }
        else { frill(p, [[67, 25, -9, -2], [69, 19, -11, -6], [74, 13, -7, -9]]); frill(p, [[70, 27, 10, 3], [74, 21, 13, 1], [79, 16, 11, -2], [85, 12, 7, -5]]); before(p, q => tube(q, [[62, 36, 6], [69, 24, 3.6], [77, 14 + v, 2.4], [88, 9 + v, 1.6], [98, 11 - v, 0.8]], tevalSkin)) } }
      if (!back) tail()
      splash(p, 108, foot, step)
      tevalWing(p, swing<Knot>([[54, 38, 5], [39, 27, 7.4], [23, 18, 6.2], [5, 12, 1]], [54, 38], b * 0.8), -1); tevalWing(p, swing<Knot>([[70, 40, 5], [85, 45, 7.4], [98, 56, 6.2], [109, 74, 1]], [70, 40], -b * 0.4), 1, 0.92)
      before(p, q => q.ellipse(cx, 41, 10, 10, (x, y) => { const k = Math.abs(x + 0.5 - cx); return !back && k < 6 && y > 36 ? (y % 3 === 0 ? JADE : MINT) : (x + (y >> 1) * 2) % 4 === 0 && y % 2 === 0 ? hex('#4c86a0') : x > cx + 5 ? lit(NAVY, 0.75) : NAVY }))
      if (back) { before(p, q => { q.ellipse(cx, 26, 5, 5, NAVY); for (const k of [-1, 1]) { q.line(cx + k * 2, 23, cx + k * 6, 16, JADE, 2); q.line(cx + k * 4, 26, cx + k * 11, 22, JADE, 2) } tube(q, [[cx, 38, 5], [cx, 26, 4.4]], (a, u, l) => (Math.abs(u) < 0.3 && Math.floor(a) % 4 < 2 ? MINT : tone(NAVY, l))) }); tail(); return }
      for (const k of [-1, 1]) before(p, q => { tube(q, [[cx + k * 7, 47, 3], [cx + k * 10, 54, 2.2], [cx + k * 8, 60 + s * k, 1.6]], tevalSkin); claws(q, cx + k * 8 - 2, 61 + s * k, INK, 3, 2) })
      // The head comes straight at you, low, with a fin spread at each cheek.
      const y = 44 + wave(step, 0)
      for (const k of [-1, 1]) frill(p, [[cx + k * 4, y - 5, k * 5, -11], [cx + k * 5, y - 2, k * 11, -7], [cx + k * 5, y + 1, k * 13, 0], [cx + k * 4, y + 4, k * 9, 6]])
      before(p, q => { q.poly([[cx - 6, y - 5], [cx - 2, y - 8], [cx + 2, y - 8], [cx + 6, y - 5], [cx + 7, y + 1], [cx + 4, y + 9], [cx + 2, y + 13], [cx - 2, y + 13], [cx - 4, y + 9], [cx - 7, y + 1]], (x, v) => (v > y + 9 ? MINT : x > cx + 3 ? lit(NAVY, 0.8) : x < cx - 4 ? lit(NAVY, 1.35) : NAVY)); for (const v of [-6, -3, 0, 3]) q.rect(cx - 1, y + v, 2, 1, MINT); for (const k of [-1, 1]) { q.rect(cx + (k < 0 ? -7 : 3), y - 1, 4, 3, eye); q.rect(cx + (k < 0 ? -5 : 4), y, 1, 2, INK); q.line(cx + k * 7 - (k > 0 ? 1 : 0), y - 2, cx + k * 3 - (k > 0 ? 1 : 0), y - 1, INK); q.set(cx + (k < 0 ? -2 : 1), y + 9, INK) } q.line(cx - 3, y + 11, cx + 2, y + 11, INK) })
    }
    if (back) turned(p, draw); else draw(p)
  } },

  /** An orc who roars at the sky, and the sky answers: pale blue bare chest, red plates on his shoulders, a long red skirt blown to one side with a dark iron-worked flap before it, and out at arm's length a great violet sword that the lightning strikes. */
  zurgoThundersDecree: { w: ZURGO_W, h: 80, body: 42, glow: 0.04, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 78, g = zurgoGrip(view, step), o = step % 2
    const flesh = (x0: number, w: number, t = 1): Fill => x => lit(x < x0 + w * 0.3 ? lit(ORC, 1.25) : x > x0 + w * 0.72 ? lit(ORC, 0.76) : ORC, t)
    const sword = () => before(p, q => { const [x, y] = g, P = (pts: At[], f: Fill) => q.poly(pts.map(([u, v]) => [x + u, y + v - u * 0.22] as At), f)
      P([[-13, -1.5], [5, -1.5], [5, 1.5], [-13, 1.5]], u => ((Math.floor(u) % 3 === 0) ? lit(GARNET, 0.6) : GARNET)); P([[-15, -2.5], [-12, -2.5], [-12, 2.5], [-15, 2.5]], TIN)
      P([[8, -5], [16, -6], [22, -4], [30, -7], [38, -6], [42, -1], [36, 4], [28, 3], [22, 5], [15, 3], [8, 5]], (u, v) => { const k = v - y + (u - x) * 0.22; return k < -3 ? hex('#a77cf0') : k > 2 ? hex('#3c2270') : VIOLET })
      for (const u of [14, 20, 26, 32]) { P([[u, -2], [u + 3, -3], [u + 2, 1], [u - 1, 2]], hex('#341c5e')) }
      P([[5, -8], [9, -6], [9, 6], [5, 8], [3, 3], [3, -3]], lit(VIOLET, 0.7)); P([[5, -2], [8, -2], [8, 2], [5, 2]], hex('#e7c8ff')) })
    const arm = (pts: At[], t = 1) => before(p, q => { const [a, e, h] = pts; tube(q, [[a[0], a[1], 5.2], [e[0], e[1], 4.4]], (_s, _u, l) => lit(tone(ORC, l), t)); tube(q, [[e[0], e[1], 4.6], [h[0], h[1], 3.6]], (k, _u, l, f) => lit(f > 0.82 ? tone(ORC, l) : Math.floor(k) % 5 === 0 ? TIN : tone(GARNET, l), t)) })
    const fist = (x: number, y: number, t = 1) => before(p, q => { q.ellipse(x, y, 4.2, 4, lit(ORC, t)); for (const u of [-2, 1]) q.rect(x + u, y - 2, 1, 4, lit(BRUISE, t)) })
    /** The plates of a shoulder: red, each with a rim of tin. */
    const spaulder = (x: number, y: number, k: number, t = 1) => before(p, q => { for (let i = 2; i >= 0; i--) q.ellipse(x + k * i * 2.6, y + i * 4, 8 - i * 0.7, 5, (u, v) => lit(v > y + i * 4 + 2 ? TIN : u * k < x * k - 2 ? lit(GARNET, 1.2) : (u + v) % 6 === 0 ? lit(GARNET, 0.65) : GARNET, t)); q.ellipse(x, y - 1, 3, 2, TIN) })
    const boot = (x: number, lift: number, t: number, side: boolean, plates = false) => before(p, q => { const f = foot - lift; q.poly([[x - 5, 52 + d], [x + 6, 52 + d], [x + 5, f - 4], [x - 5, f - 4]], (u, v) => lit(plates && v < 64 ? ((v % 4 === 0) ? TIN : u < x ? lit(GARNET, 1.2) : GARNET) : v % 5 === 0 ? lit(BOOT, 1.5) : u > x + 2 ? lit(BOOT, 0.75) : BOOT, t)); q.poly(side ? [[x - 6, f - 6], [x + 5, f - 6], [x + 12, f - 2], [x + 12, f], [x - 6, f]] : [[x - 6, f - 6], [x + 6, f - 6], [x + 8, f], [x - 8, f]], (_, v) => lit(v > f - 2 ? lit(BOOT, 0.6) : BOOT, t)); q.rect(x - 5, f - 7, 11, 1, lit(GARNET, t)) })
    const cloth = (x0: number): Fill => (x, y) => ((x * 2 + y + x0) % 11 < 2 ? lit(GARNET, 0.66) : (x * 2 + y + x0) % 11 < 4 ? lit(GARNET, 1.2) : GARNET)
    const flap = (x: number, lean: number) => before(p, q => { q.poly([[x - 6, 45 + d], [x + 6, 45 + d], [x + 7 + lean, 64 + d], [x + lean, 67 + d], [x - 7 + lean, 64 + d]], hex('#3a3440')); q.line(x - 6, 46 + d, x - 7 + lean, 64 + d, TIN); q.line(x + 5, 46 + d, x + 6 + lean, 64 + d, TIN); const l = Math.round(lean / 2); q.rect(x - 1 + l, 49 + d, 2, 14, TIN); for (const v of [51, 56, 61]) { q.rect(x - 4 + l, v + d, 8, 1, TIN); q.set(x - 4 + l, v + 1 + d, TIN); q.set(x + 3 + l, v + 1 + d, TIN) } })
    if (view === 'side') {
      const x = 54
      arm([[x + 5, 30 + d], [x + 1, 40 + d], [x - 6, 47 + d + s]], 0.72); fist(x - 9, 50 + d + s, 0.75)
      before(p, q => { q.poly([[x + 2, 46 + d], [x - 9, 46 + d], [x - 20, 56 + s], [x - 34, 60 - s * 2], [x - 38, 66 - s * 2], [x - 26, 68 + s], [x - 22, 73], [x - 8, 72 + s], [x + 4, 66]], cloth(0)) })
      boot(x - 2 - s * 8, s < 0 ? 2 : 0, 0.7, true); boot(x + 1 + s * 8, s > 0 ? 2 : 0, 1, true, true)
      before(p, q => { q.poly([[x - 9, 46 + d], [x + 3, 46 + d], [x, 58 + s], [x - 8, 67 + s], [x - 20, 64 - s]], cloth(4)) }); flap(x + 7, 3 + s)
      before(p, q => { q.poly([[x - 9, 28 + d], [x - 4, 23 + d], [x + 8, 24 + d], [x + 12, 32 + d], [x + 9, 40 + d], [x + 8, 47 + d], [x - 8, 47 + d]], flesh(x - 9, 21)); q.line(x + 2, 35 + d, x + 11, 34 + d, BRUISE); q.line(x + 4, 39 + d, x + 8, 39 + d, BRUISE); q.line(x + 4, 42 + d, x + 8, 42 + d, BRUISE); q.poly([[x - 9, 27 + d], [x - 1, 24 + d], [x - 2, 40 + d], [x - 9, 42 + d]], LEATHER); q.rect(x - 9, 45 + d, 19, 3, LEATHER); q.rect(x + 6, 44 + d, 4, 5, TIN) })
      // His head lies right back, and the jaw points at the clouds.
      before(p, q => { const y = 14 + d; q.poly([[x - 5, y + 12], [x - 9, y + 4], [x - 8, y - 3], [x - 1, y - 8], [x + 7, y - 9], [x + 9, y - 6], [x + 4, y - 1], [x + 11, y - 3 + o], [x + 14, y + 1 + o], [x + 10, y + 7], [x + 6, y + 12]], (u, v) => (v < y - 4 ? lit(ORC, 1.25) : u < x - 3 ? lit(ORC, 0.85) : ORC)); q.poly([[x + 2, y - 1], [x + 8, y - 6], [x + 12, y - 2 + o], [x + 7, y + 3]], hex('#5b1626')); q.line(x + 6, y + 1, x + 9, y - 2 + o, hex('#c05a68'), 2); for (const [a, c] of [[6, -5], [8, -7], [10, -4 + o], [12, -2 + o]]) q.rect(x + a, y + c, 1, 2, WHITE)
        q.line(x - 1, y - 4, x + 2, y - 5, INK); q.line(x - 1, y - 3, x + 1, y - 3, BRUISE); q.poly([[x - 8, y - 4], [x - 2, y - 8], [x - 4, y - 2], [x - 6, y + 5], [x - 11, y + 8], [x - 15, y + 6 + s], [x - 11, y + 2]], hex('#33262c')); q.poly([[x - 3, y + 4], [x - 10, y + 1], [x - 4, y]], lit(ORC, 1.1)) })
      sword(); arm([[x, 31 + d], [x + 9, 38 + d], [g[0] - 3, g[1] + 1]]); fist(g[0], g[1]); spaulder(x - 2, 27 + d, 0.6); return
    }
    const back = view === 'back', cx = 50, drawn = (p0: Pixels) => {
      const was = p; p = p0
      const skirt = () => before(p, q => q.poly([[cx + 8, 46 + d], [cx - 10, 46 + d], [cx - 18, 55], [cx - 30, 61 - s], [cx - 38, 62 + s * 2], [cx - 35, 68 + s], [cx - 27, 70 - s], [cx - 20, 74], [cx - 9, 72 + s], [cx + 1, 66], [cx + 8, 58]], cloth(0)))
      const sash = () => before(p, q => { q.poly([[cx - 9, 45 + d], [cx - 20, 46 - s], [cx - 34, 50 + s], [cx - 42, 47 + s * 2], [cx - 38, 52 + s * 2], [cx - 32, 54 + s], [cx - 18, 51 - s], [cx - 8, 49 + d]], lit(GARNET, 0.8)) })
      sash()
      if (!back) skirt()
      boot(cx - 9, s > 0 ? 3 : 0, 0.9, false); boot(cx + 11, s < 0 ? 3 : 0, 1, false, !back)
      if (back) skirt()
      else { before(p, q => q.poly([[cx - 11, 46 + d], [cx + 3, 46 + d], [cx + 1, 58], [cx - 7, 68 + s], [cx - 18, 69 - s]], cloth(5))); flap(cx, -3 - s) }
      const free = () => { arm([[cx - 16, 30 + d], [cx - 24, 38 + d], [cx - 32, 34 + d - s]]); fist(cx - 35, 32 + d - s) }, armed = () => { sword(); arm([[cx + 16, 30 + d], [cx + 21, 39 + d], [g[0] - 3, g[1]]], 0.95); fist(g[0], g[1]) }
      if (back) { free(); armed() }
      before(p, q => { q.poly([[cx - 17, 28 + d], [cx - 8, 23 + d], [cx + 8, 23 + d], [cx + 17, 28 + d], [cx + 14, 37 + d], [cx + 10, 47 + d], [cx - 10, 47 + d], [cx - 14, 37 + d]], flesh(cx - 16, 32))
        if (back) { q.poly([[cx - 17, 25 + d], [cx + 17, 25 + d], [cx + 13, 41 + d], [cx - 13, 41 + d]], (x, y) => (y > 38 + d ? TIN : Math.abs(x + 0.5 - cx) < 1 ? INK : (x + y) % 8 === 0 ? lit(GARNET, 0.6) : GARNET)) }
        else { q.line(cx, 26 + d, cx, 44 + d, BRUISE); for (const k of [-1, 1]) { q.line(cx + k * 2, 34 + d, cx + k * 9, 33 + d, BRUISE); q.line(cx + k * 9, 33 + d, cx + k * 12, 30 + d, BRUISE); q.poly([[cx + k * 10, 23 + d], [cx + k * 17, 27 + d], [cx + k * 13, 39 + d], [cx + k * 12, 30 + d]], LEATHER) } for (const v of [37, 41]) q.rect(cx - 5, v + d, 11, 1, lit(ORC, 0.76)) }
        q.rect(cx - 11, 45 + d, 22, 4, (_, y) => (y < 46 + d ? lit(LEATHER, 1.5) : LEATHER)) })
      if (!back) { before(p, q => { q.ellipse(cx, 46.5 + d, 4, 3.4, TIN); q.ellipse(cx, 46.5 + d, 1.8, 1.6, LEATHER) }); free(); armed() }
      spaulder(cx - 16, 26 + d, -1); spaulder(cx + 16, 26 + d, 1, 0.9)
      before(p, q => { const y = 8 + d
        for (const k of [-1, 1]) { q.poly([[cx + k * 6, y + 4], [cx + k * 13, y + 5], [cx + k * 7, y + 11]], lit(ORC, k < 0 ? 1.2 : 0.8)); q.rect(cx + k * 9 - 1, y + 9, 1, 3, TIN) }
        q.poly([[cx - 5, y - 2], [cx + 5, y - 2], [cx + 8, y + 3], [cx + 9, y + 12], [cx + 6, y + 18], [cx - 6, y + 18], [cx - 9, y + 12], [cx - 8, y + 3]], flesh(cx - 9, 18))
        if (back) { q.poly([[cx - 6, y - 3], [cx + 6, y - 3], [cx + 8, y + 5], [cx + 5, y + 11], [cx + 2, y + 13], [cx + 2 + s, y + 23], [cx - 2 + s, y + 23], [cx - 2, y + 13], [cx - 5, y + 11], [cx - 8, y + 5]], (x, v) => (v > y + 12 && v < y + 15 ? TIN : (x * 3 + (v >> 2)) % 7 < 1 ? hex('#57444c') : hex('#33262c'))); return }
        q.poly([[cx - 6, y], [cx - 4, y - 4], [cx + 4, y - 4], [cx + 6, y], [cx + 2, y - 1], [cx - 2, y - 1]], hex('#33262c'))
        // Seen from under the chin: more mouth than face.
        for (const k of [-1, 1]) { q.line(cx + k * 6 - (k > 0 ? 1 : 0), y, cx + k * 2 - (k > 0 ? 1 : 0), y + 2, INK, 1); q.rect(cx + (k < 0 ? -5 : 2), y + 3, 3, 1, BRUISE) } q.rect(cx - 2, y + 2, 4, 2, lit(ORC, 1.3)); q.set(cx - 2, y + 3, BRUISE); q.set(cx + 1, y + 3, BRUISE)
        q.poly([[cx - 6, y + 6], [cx - 3, y + 4], [cx + 3, y + 4], [cx + 6, y + 6], [cx + 6, y + 13 + o], [cx + 3, y + 16 + o], [cx - 3, y + 16 + o], [cx - 6, y + 13 + o]], hex('#5b1626')); q.ellipse(cx, y + 13 + o, 3.5, 2, hex('#c05a68')); for (const u of [-4, -2, 1, 3]) q.rect(cx + u, y + 5, 1, 2, WHITE); for (const u of [-5, 3]) q.rect(cx + u, y + 11 + o, 2, 4, hex('#fff6dc'))
      })
      p = was
    }
    if (back) turned(p, drawn); else drawn(p)
  }, spark(p, view, step) {
    const [gx, gy] = zurgoGrip(view, step), F = (pts: At[]) => (view === 'back' ? pts.map(([x, y]) => [ZURGO_W - 1 - x, y] as At) : pts), k = [0, 3, -2, 2][step % 4], at = (u: number, v: number): At => [gx + u, gy + v - u * 0.22]
    arc(p, F([[gx + 12 + k, 1], [gx + 18 + k, 9], [gx + 13, 13], at(23 + k, -12), at(20, -5)]), 2)
    arc(p, F([at(9, 7), at(15, 9 + k * 0.5), at(20, 6), at(27, 10 - k * 0.5), at(33, 5)])); arc(p, F([at(24, -7), at(30, -11 + k * 0.5), at(34, -7), at(41, -10)])); if (step % 2) arc(p, F([at(0, -5), at(4, -9), at(8, -6)]))
  } },
} satisfies Record<string, Beast>
