import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, orb, sink, STEEL, WHITE } from './tools.ts'

type Pt = [number, number]
type Bead = [x: number, y: number, r: number]

/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A limb through several joints, as thick as asked at each, lit as something round. */
const tube = (p: Pixels, at: Bead[], f: RGB, skin?: (x: number, y: number, c: RGB) => RGB) => at.forEach(([x, y, r], i) => {
  const [u, v, q] = at[i - 1] ?? [x, y, r], n = Math.max(1, Math.ceil(Math.hypot(x - u, y - v)))
  for (let k = i ? 1 : 0; k <= n; k++) { const t = k / n, a = u + (x - u) * t, b = v + (y - v) * t, c = q + (r - q) * t, tone = ball(f, a, b, c, c) as (x: number, y: number) => RGB; p.ellipse(a, b, c, c, skin ? (g, h) => skin(g, h, tone(g, h)) : tone) }
})
/** A horn, tooth or claw: from its root one way, so long, bending as it goes, to a point. */
const horn = (p: Pixels, x: number, y: number, way: number, long: number, thick: number, bend: number, f: RGB) => {
  const n = Math.ceil(long), hi = lit(f, 1.35), lo = lit(f, 0.66)
  for (let i = 0; i <= n; i++) {
    const t = i / n, r = thick * (1 - t * 0.92), a = way + bend * t
    p.ellipse(x, y, Math.max(0.75, r), Math.max(0.75, r), (u, v) => (r > 1.1 && u + 0.5 - x + (v + 0.5 - y) > r * 0.5 ? lo : u + 0.5 - x < -r * 0.3 && t < 0.8 ? hi : f))
    x += Math.cos(a) * long / n; y += Math.sin(a) * long / n
  }
}
/** A smooth curve through beads. */
const smooth = (at: Bead[], per = 9): Bead[] => {
  const out: Bead[] = []
  for (let i = 0; i + 1 < at.length; i++) for (let k = 0; k < per; k++) {
    const a = at[i - 1] ?? at[i], b = at[i], c = at[i + 1], d = at[i + 2] ?? c, t = k / per
    out.push([0, 1, 2].map(j => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t)) as Bead)
  }
  return [...out, at[at.length - 1]]
}
const deg = (a: number) => (a * Math.PI) / 180

/** Where the Rager's stacks end, by view, for the sparks that jump between them. */
const stacks = (view: string, step: number): Pt[] => { const d = sink(step); return view === 'side' ? [[15, 9 + d], [24, 4 + d]] : view === 'back' ? [[29, 4 + d], [45, 6 + d]] : [[26, 6 + d], [42, 4 + d]] }

/** Apocalypse. */
export const APOCALYPSE = {
  /** A brown boulder of a beast, all ivory horns, with black ram's horns about a mouth that never shuts; in its fist a small green ghost, for sale. */
  spiritmonger: { w: 84, h: 66, body: 43, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 42, foot = 63, s = legs(step), d = sink(step)
    const hide = hex('#83523a'), pale = hex('#a46a4a'), ivory = hex('#f0dca6'), coal = hex('#2c2536'), gum = hex('#e08a94'), maw = hex('#6a1d2a'), mint = hex('#bdf0cc')
    const scaly = (x: number, y: number, c: RGB): RGB => { const X = Math.floor(x), Y = Math.floor(y), row = Math.floor(Y / 4), u = (X + (row % 2) * 3 + 60) % 6, v = Y % 4; return (v === 3 && u > 0 && u < 5) || (v === 2 && (u === 0 || u === 5)) ? lit(c, 0.84) : c }
    const hump = (q: Pixels, x: number, y: number, rx: number, ry: number) => { const f = ball(hide, x, y, rx, ry) as (x: number, y: number) => RGB; q.ellipse(x, y, rx, ry, (a, b) => scaly(a, b, f(a, b))) }
    const spikes = (q: Pixels, x: number, y: number, rx: number, ry: number, list: [number, number, number][], bend: number) => { for (const [a, long, thick] of list) horn(q, x + Math.cos(deg(a)) * rx * 0.86, y + Math.sin(deg(a)) * ry * 0.86, deg(a), long, thick, bend * (a < -90 ? 1 : -1), ivory) }
    const curl = (q: Pixels, x: number, y: number, dir: number, k = 1) => {
      const at = smooth(([[-6, -5, 4], [0, -9, 4.8], [7, -6, 4.6], [9, 1, 4], [5, 7, 3], [-1, 6, 2], [-2, 2, 1.1], [0, 0, 0.8]] as Bead[]).map(([u, v, r]) => [x + dir * u * k, y + v * k, r * k]), 5)
      at.forEach(([u, v, r], i) => q.ellipse(u, v, r, r, i % 3 < 1 ? lit(coal, 0.45) : ball(lit(coal, 1.12), u, v, r, r)))
    }
    const fist = (q: Pixels, x: number, y: number, dir: number, claws: number[], tone = 1) => { for (const a of claws) horn(q, x + Math.cos(deg(a)) * 5, y + Math.sin(deg(a)) * 5, deg(a), 7, 2, dir * 0.9, lit(ivory, tone)); orb(q, x, y, 7, 6, lit(pale, tone)); for (const k of [-3, 0, 3]) q.line(x + k, y - 1, x + k, y + 3, lit(hide, tone * 0.72)) }
    const ghost = (q: Pixels, x: number, y: number, tail: Bead[]) => {
      tube(q, smooth([[x, y + 2, 3], ...tail], 6), mint); orb(q, x, y, 4.6, 4.8, mint)
      if (back) return
      q.rect(x - 3, y - 2, 2, 2, INK); q.rect(x + 1, y - 2, 2, 2, INK); q.ellipse(x, y + 2.4, 1.6, 1.6 + d * 0.6, hex('#3f7a62')); q.rect(x - 4, y - 4, 2, 1, hex('#7fbf9c')); q.rect(x + 2, y - 4, 2, 1, hex('#7fbf9c'))
    }
    const leg = (q: Pixels, x: number, lift: number, tone: number) => { tube(q, [[x, back ? 53 : 49, back ? 6.6 : 8], [x, foot - 5 - lift, back ? 5.6 : 6.4]], lit(hide, tone)); if (back) return; for (const k of [-5, -1, 3]) q.poly([[x + k, foot - 3 - lift], [x + k + 3, foot - 3 - lift], [x + k + 1.5 + (side ? 2 : 0), foot + 1 - lift]], lit(ivory, tone)) }
    if (side) {
      const bx = 34, by = 36 + d, hx = 61, hy = 30 + d
      // The far fist, on its knuckles.
      tube(p, [[48, 42, 8], [55 - s * 3, 50, 6.5], [59 - s * 5, 55 - (s < 0 ? 2 : 0), 6]], lit(hide, 0.66)); fist(p, 60 - s * 5, 56 - (s < 0 ? 2 : 0), -1, [20, 60], 0.72)
      leg(p, 28 - s * 4, s < 0 ? 2 : 0, 0.66)
      spikes(p, bx, by, 27, 19, [[-176, 10, 2.8], [-150, 13, 3.2], [-126, 14, 3.4], [-104, 13, 3.4], [-82, 14, 3.4], [-60, 12, 3]], -0.7)
      hump(p, bx, by, 27, 19)
      for (const [x, y, a] of [[17, 30, -140], [30, 25, -115], [44, 27, -95]]) before(p, q => horn(q, x, y, deg(a), 9, 2.6, -0.6, ivory))
      before(p, q => leg(q, 21 + s * 4, s > 0 ? 2 : 0, 1))
      before(p, q => {
        orb(q, hx - 2, hy + 1, 10, 11, pale)
        q.poly([[hx - 2, hy + 3], [hx + 13, hy - 5], [hx + 15, hy + 2], [hx + 11, hy + 11 + d], [hx + 1, hy + 11]], maw); q.poly([[hx + 1, hy + 9], [hx + 11, hy + 6 + d], [hx + 10, hy + 10 + d], [hx + 2, hy + 11]], gum)
        tube(q, [[hx - 1, hy - 5, 5.5], [hx + 7, hy - 6, 4.6], [hx + 13, hy - 6, 3.4]], pale); tube(q, [[hx - 3, hy + 11, 4], [hx + 5, hy + 13 + d, 3.4], [hx + 11, hy + 12 + d, 2.6]], pale)
        for (let i = 0; i < 5; i++) { q.rect(hx + 4 + i * 2.4, hy - 2, 2, 3 - (i % 2), i % 2 ? lit(WHITE, 0.85) : WHITE); if (i < 4) q.rect(hx + 3 + i * 2.4, hy + 8 + d + (i % 2), 2, 2, i % 2 ? WHITE : lit(WHITE, 0.85)) }
        horn(q, hx + 8, hy + 12 + d, deg(-60), 11, 2.2, -0.7, ivory)
        q.rect(hx + 14, hy - 8, 2, 1, INK); q.rect(hx + 4, hy - 9, 3, 2, hex('#ffd84a')); q.set(hx + 6, hy - 9, INK); q.line(hx + 2, hy - 11, hx + 7, hy - 10, lit(hide, 0.55), 1)
      })
      before(p, q => curl(q, hx - 7, hy + 2, -1, 0.92))
      before(p, q => { tube(q, [[42, 41 + d, 9.5], [44, 51, 8], [54 + s * 2, 55, 6.4]], hide, scaly); horn(q, 37, 44 + d, deg(-160), 9, 2.6, 0.7, ivory) })
      before(p, q => { const x = 60 + s * 2; ghost(q, x + 9, 51 - d, [[x + 4, 54, 3], [x + 1, 60, 2.4], [x - 6 - d, 63, 1]]) })
      before(p, q => { orb(q, 59 + s * 2, 56, 6, 5.4, pale); for (const k of [-3, 0, 3]) q.line(61 + s * 2 + k, 53, 62 + s * 2 + k, 58, lit(hide, 0.72)); horn(q, 64 + s * 2, 58, deg(10), 6, 1.8, 0.9, ivory) })
      return
    }
    const e = back ? -1 : 1, by = 36 + d
    if (!back) { leg(p, cx - 11, s > 0 ? 2 : 0, 0.85); leg(p, cx + 11, s < 0 ? 2 : 0, 0.7) }
    if (back) { curl(p, cx - 20, 42 + d, -1, 0.8); curl(p, cx + 20, 42 + d, 1, 0.8) }
    spikes(p, cx, by, 27, 20, [[-172, 10, 2.8], [-150, 13, 3.2], [-126, 14, 3.4], [-102, 13, 3.4], [-78, 13, 3.4], [-54, 14, 3.4], [-30, 13, 3.2], [-8, 10, 2.8]], 0.7)
    // The free fist swings by its side, the other is held up with the goods.
    const free = (q: Pixels) => { const y = 54 - (s < 0 ? 3 : 0); fist(q, cx + e * 29, y, e, back ? [70, 110] : [50, 90, 130], 0.9); tube(q, [[cx + e * 21, 36 + d, 9], [cx + e * 30, 43 + d, 8], [cx + e * 29, y - 4, 6.4]], lit(hide, 0.9), scaly); if (!back) { orb(q, cx + e * 29, y, 6.4, 5, lit(pale, 0.9)); for (const k of [-3, 0, 3]) q.line(cx + e * 29 + k, y, cx + e * 29 + k, y + 3, lit(hide, 0.6)) } }
    const goods = (q: Pixels) => tube(q, [[cx - e * 21, 36 + d, 9], [cx - e * 31, 45 + d, 8], [cx - e * 29, 50 + s, 6.4]], hide, scaly)
    const wares = (q: Pixels) => { const x = cx - e * 30, y = 50 + s; ghost(q, back ? x + 5 : x, y - (back ? 17 : 11), [[x, y - 3, 3], [x + 1, y + 7, 2.6], [x + e * (4 + s * 2), y + 11, 1.2]]) }
    if (back) { free(p); wares(p); before(p, goods) }
    hump(p, cx, by, 27, 20)
    if (back) {
      before(p, q => leg(q, cx - 11, s > 0 ? 2 : 0, 1)); before(p, q => leg(q, cx + 11, s < 0 ? 2 : 0, 0.84))
      for (const [x, y, a] of [[cx - 13, 33, -115], [cx + 12, 33, -65], [cx, 27, -95], [cx - 7, 43, -110], [cx + 8, 44, -70]]) before(p, q => horn(q, x, y + d, deg(a), 10, 2.8, a < -90 ? 0.5 : -0.5, ivory))
      return
    }
    for (const [x, a] of [[cx - 9, -110], [cx + 9, -70]]) before(p, q => horn(q, x, 25 + d, deg(a), 9, 2.6, a < -90 ? 0.5 : -0.5, ivory))
    before(p, free); before(p, goods)
    const hy = 40 + d
    before(p, q => { curl(q, cx - 14, hy - 2, -1, 0.95); curl(q, cx + 14, hy - 2, 1, 0.95) })
    before(p, q => {
      orb(q, cx, hy + 1, 11.5, 12.5, pale); orb(q, cx, hy - 6, 6, 4.5, lit(pale, 1.1))
      q.ellipse(cx, hy + 4, 8.6, 6.4 + d * 0.8, maw); q.ellipse(cx, hy + 7, 5.4, 3, gum); q.rect(cx - 1, hy + 5, 1, 4, lit(gum, 0.8))
      for (let i = -3; i <= 3; i++) { const u = cx + i * 2.2 - 1, k = Math.abs(i); q.rect(u, hy - 1 + (k > 2 ? 2 : k > 1 ? 1 : 0), 2, k % 2 ? 3 : 2, i % 2 ? WHITE : lit(WHITE, 0.86)); if (k < 3) q.rect(u, hy + 8 - (k > 1 ? 1 : 0) + d, 2, 2, i % 2 ? lit(WHITE, 0.86) : WHITE) }
      q.rect(cx - 3, hy - 5, 2, 1, INK); q.rect(cx + 1, hy - 5, 2, 1, INK)
      for (const k of [-1, 1]) { const x = cx + (k < 0 ? -8 : 5); q.rect(x, hy - 6, 3, 2, hex('#ffd84a')); q.set(x + (k < 0 ? 2 : 0), hy - 5, INK); q.line(cx + k * 9 - (k > 0 ? 1 : 0), hy - 9, cx + k * 4, hy - 7, lit(hide, 0.55)); horn(q, cx + k * 9, hy + 10, deg(k < 0 ? -140 : -40), 12, 2.4, k * -1.2, ivory) }
    })
    before(p, wares)
    before(p, q => { const x = cx - 29, y = 50 + s; orb(q, x, y, 6.6, 5.4, pale); for (const k of [-4, -1, 2]) horn(q, x + k, y + 1, deg(100), 5, 1.5, -0.5, ivory) })
  } },

  /** A long green snake with a copper back, up out of a pool that comes along with it: it has heard what you were going to say, and no. */
  mysticSnake: { w: 72, h: 62, body: 38, spark(p, view, step) {
    // The pool leaps where the last spell went into it.
    const x = view === 'back' ? 7 : 64, k = [0, 3, 5, 2][step], ice = hex('#cdf3ff'), sea = hex('#7cc8ee')
    p.poly([[x, 36 - k], [x + 2, 40 - k], [x, 47 - k], [x - 2, 40 - k]], (u, v) => (u < x ? WHITE : v % 3 ? ice : sea)); for (const [u, v] of [[-4, 3], [3, 1], [-3, -4], [4, -5]]) p.rect(x + u, 44 + v - ((k + u + 5) % 5), 1, 2, u % 2 ? ice : sea); p.rect(x - 1, 49 - k, 2, 6 + k, ice); p.rect(x - 3, 54, 6, 1, WHITE)
  }, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 36, s = legs(step), d = sink(step), e = back ? -1 : 1
    const leaf = hex('#6fc05a'), copper = hex('#c86a34'), belly = hex('#e2b266'), spot = hex('#f4e36a'), navy = hex('#1f2c54'), sea = hex('#3f8fc4'), foam = hex('#a9e2f4')
    p.ellipse(cx, 56, 34, 4.6, (x, y) => { const u = (x - cx) / 34, v = (y + 0.5 - 56) / 4.6, r = Math.sqrt(u * u + v * v); return r > 0.86 ? foam : Math.floor(r * 7 + step) % 4 === 0 ? lit(sea, 1.35) : sea })
    /** The body: green and round, copper stitches down the back, banded gold below. `under` says which way the belly lies, as a turn from the way it goes. */
    const snake = (q: Pixels, at: Bead[], under: number, from = 0) => {
      const line = smooth(at, 10), far = line.map((b, i) => (i ? Math.hypot(b[0] - line[i - 1][0], b[1] - line[i - 1][1]) : 0)); let gone = 0
      line.forEach(([x, y, r], i) => {
        gone += far[i]; const n = line[Math.min(i + 1, line.length - 1)], m = line[Math.max(i - 1, 0)], a = Math.atan2(n[1] - m[1], n[0] - m[0]), ux = -Math.sin(a) * under, uy = Math.cos(a) * under, f = ball(leaf, x, y, r, r) as (x: number, y: number) => RGB, band = Math.floor(gone / 2) % 2 === 0
        q.ellipse(x, y, r, r, (g, h) => { const t = ((g + 0.5 - x) * ux + (h + 0.5 - y) * uy) / r; return i < from ? f(g, h) : t > 0.42 ? (band ? belly : lit(copper, 0.9)) : t < -0.62 ? (band ? copper : lit(leaf, 0.7)) : f(g, h) })
        if (i % 6 === 3 && r > 3) q.set(x - ux * r * 0.3, y - uy * r * 0.3, spot)
      })
    }
    if (side) {
      const hx = 47 + s, hy = 14 + d
      snake(p, [[5 + s * 2, 38 - s * 2, 0.8], [8 + s, 47, 1.8], [18, 53, 3.6], [34, 53, 5], [48, 50, 5.4], [49, 41, 5.4]], 1)
      before(p, q => snake(q, [[49, 44, 5.4], [44, 37, 5.4], [32, 35, 5.4], [22 - s * 2, 29, 5.2], [20 - s * 2, 18, 5], [27, 9 + d, 4.8], [38, 8 + d, 4.6], [44 + s, 12 + d, 4.6]], 1))
      before(p, q => {
        q.poly([[hx, hy + 2], [hx + 11, hy + 1], [hx + 9, hy + 8 + d], [hx, hy + 8]], hex('#8f2f46')); tube(q, [[hx - 1, hy + 6, 2.8], [hx + 5, hy + 9 + d, 1.9], [hx + 9, hy + 9 + d, 1.3]], lit(leaf, 0.9)); q.line(hx, hy + 9, hx + 8, hy + 10 + d, belly)
        orb(q, hx, hy, 6.4, 5.4, leaf); q.poly([[hx, hy - 5], [hx + 7, hy - 4], [hx + 14, hy], [hx + 14, hy + 3], [hx + 2, hy + 4]], (_x, y) => (y < hy - 2 ? lit(leaf, 1.25) : y > hy + 2 ? lit(leaf, 0.72) : leaf))
        q.poly([[hx - 6, hy + 1], [hx + 1, hy - 2], [hx + 8, hy - 2], [hx + 8, hy], [hx + 1, hy + 2]], navy); q.rect(hx + 2, hy - 2, 3, 3, hex('#ff7a3c')); q.rect(hx + 3, hy - 2, 1, 3, INK); q.line(hx + 1, hy - 4, hx + 6, hy - 3, lit(leaf, 0.55)); q.set(hx + 13, hy + 1, INK)
        q.rect(hx + 11, hy + 4, 1, 3, WHITE); q.rect(hx + 8, hy + 4, 1, 2, WHITE)
      })
      const t = [5, 8, 3, 7][step]; p.line(hx + 8, hy + 7 + d, hx + 8 + t, hy + 9 + d, hex('#e0506a')); p.line(hx + 8 + t, hy + 9 + d, hx + 10 + t, hy + 7 + d, hex('#e0506a')); p.line(hx + 8 + t, hy + 9 + d, hx + 10 + t, hy + 11 + d, hex('#e0506a'))
      return
    }
    const X = (x: number) => cx + e * (x - 32), hx = X(33) + s * 2, hy = 15 + d, turn = e
    snake(p, ([[8 + s * 2, 37 + s * 2, 0.8], [6 + s, 45, 1.8], [12, 48, 3.4], [28, 45, 4.4], [46, 46, 5], [52, 51, 5]] as Bead[]).map(([x, y, r]) => [X(x), y, r]), turn)
    const front = (q: Pixels) => snake(q, ([[52, 49, 5], [44, 54, 5.2], [26, 54, 5.4], [16, 49, 5.4], [21, 42, 5.4], [31, 40, 5.4]] as Bead[]).map(([x, y, r]) => [X(x), y, r]), -turn)
    const neck = (q: Pixels) => {
      const line = smooth([[X(27), 42, 5.4], [X(39), 37, 5.4], [X(41) + s, 29, 5.6], [X(34), 22 + d, 6.4], [hx, hy + 2, 5.4]], 9)
      line.forEach(([x, y, r], i) => { const f = ball(leaf, x, y, r, r) as (x: number, y: number) => RGB; q.ellipse(x, y, r, r, (g, h) => { const t = (g + 0.5 - x) / r; return Math.abs(t) < (back ? 0.2 : 0.56) ? (back ? (Math.floor(i / 2) % 2 ? copper : lit(leaf, 0.7)) : Math.floor(h / 2) % 2 ? belly : lit(copper, 1.05)) : f(g, h) }); if (i % 6 === 2) { q.set(x - r * 0.75, y, spot); q.set(x + r * 0.6, y, spot) } })
    }
    before(p, front); before(p, neck)
    before(p, q => {
      if (back) { orb(q, hx, hy - 2, 7.4, 6, leaf); q.poly([[hx - 5, hy - 5], [hx + 5, hy - 5], [hx + 3, hy - 10], [hx - 3, hy - 10]], lit(leaf, 1.2)); for (let i = 0; i < 6; i++) q.rect(hx - 1, hy - 7 + i * 2, 2, 1, copper); q.rect(hx - 8, hy - 2, 2, 2, navy); q.rect(hx + 6, hy - 2, 2, 2, navy); return }
      const k = 8 + d
      q.poly([[hx - 5, hy + 1], [hx + 5, hy + 1], [hx + 4, hy + k], [hx - 4, hy + k]], hex('#8f2f46')); q.rect(hx - 4, hy + k - 1, 8, 2, lit(leaf, 0.9)); q.rect(hx - 3, hy + k, 6, 1, belly)
      orb(q, hx, hy - 3, 8.4, 6, leaf); q.poly([[hx - 6, hy - 3], [hx + 6, hy - 3], [hx + 5, hy + 3], [hx - 5, hy + 3]], lit(leaf, 1.14)); q.rect(hx - 4, hy + 2, 8, 1, lit(leaf, 0.72))
      q.poly([[hx - 9, hy - 2], [hx - 7, hy - 5], [hx - 2, hy - 2], [hx - 3, hy], [hx - 7, hy]], navy); q.poly([[hx + 9, hy - 2], [hx + 7, hy - 5], [hx + 2, hy - 2], [hx + 3, hy], [hx + 7, hy]], navy)
      for (const x of [hx - 7, hx + 4]) { q.rect(x, hy - 4, 3, 3, hex('#ff7a3c')); q.rect(x + 1, hy - 4, 1, 3, INK) }
      q.line(hx - 8, hy - 7, hx - 3, hy - 4, lit(leaf, 0.55)); q.line(hx + 7, hy - 7, hx + 2, hy - 4, lit(leaf, 0.55)); q.set(hx - 2, hy, INK); q.set(hx + 1, hy, INK)
      q.rect(hx - 4, hy + 3, 1, 3, WHITE); q.rect(hx + 3, hy + 3, 1, 3, WHITE); for (let i = -1; i < 2; i++) q.set(hx + i * 2, hy - 7 - (i ? 0 : 1), spot)
    })
    if (!back) { const t = [4, 7, 3, 6][step], y = hy + 6; p.rect(hx - 1, y, 2, t, hex('#e0506a')); p.set(hx - 2, y + t, hex('#e0506a')); p.set(hx + 1, y + t, hex('#e0506a')); p.set(hx - 3, y + t + 1, hex('#e0506a')); p.set(hx + 2, y + t + 1, hex('#e0506a')) }
  } },

  /** A goblin who takes it very seriously: a lilac tabard cut for somebody taller, a red cape with gold clasps, a buckle with a G on it, and a sword as long as he is. */
  goblinLegionnaire: { w: 50, h: 48, body: 34, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 25, foot = 45, s = legs(step), d = sink(step), top = 23 + d, e = back ? -1 : 1
    const moss = hex('#4f9d58'), lilac = hex('#dccbf2'), red = hex('#c23a30'), hide = hex('#6b4430'), mail = hex('#b9c2d0'), gold = hex('#eebb45')
    const rings: Fill = (x, y) => ((x + y) % 2 ? mail : lit(mail, 0.6))
    const cloth = (l: number, r: number): Fill => (x, y) => { const t = (x - l) / (r - l), fold = (x + Math.floor(y / 9)) % 5 === 0 && y > top + 11; return t > 0.72 ? lit(lilac, 0.68) : fold ? lit(lilac, 0.82) : t < 0.25 ? lit(lilac, 1.4) : lilac }
    const boot = (x: number, lift: number, tone = 1) => { p.rect(x, foot - 6 - lift, 4, 5, lit(hide, tone)); p.rect(x, foot - 4 - lift, 4, 1, lit(hide, tone * 1.4)); p.rect(x - (side ? 0 : back ? 0 : 1), foot - 1 - lift, side ? 6 : 5, 2, lit(hide, tone * 0.7)) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, tone = 1) => { for (const [m, n] of [[a, b], [b, c]] as [Pt, Pt][]) { const k = Math.ceil(Math.hypot(n[0] - m[0], n[1] - m[1])); for (let i = 0; i <= k; i++) q.ellipse(m[0] + ((n[0] - m[0]) * i) / k, m[1] + ((n[1] - m[1]) * i) / k, 2.2, 2.2, (x, y) => lit(rings(x, y) as RGB, tone)) } const w: Pt = [b[0] + (c[0] - b[0]) * 0.7, b[1] + (c[1] - b[1]) * 0.7]; orb(q, w[0], w[1], 2.4, 2.4, lit(hide, tone * 1.1)); orb(q, c[0], c[1], 2.4, 2.4, lit(moss, tone)) }
    /** Point down, the way it is carried on parade. */
    const sword = (q: Pixels, x: number, y: number) => {
      q.rect(x - 1.5, y + 4, 3, foot - y - 6, (u) => (u < x - 0.5 ? WHITE : u < x + 0.5 ? STEEL : lit(STEEL, 0.65))); q.rect(x - 0.5, foot - 2, 1, 2, STEEL)
      q.rect(x - 5, y + 2, 10, 2, gold); q.rect(x - 6, y + 1, 2, 2, lit(gold, 1.2)); q.rect(x + 4, y + 1, 2, 2, lit(gold, 0.8)); q.rect(x - 1, y - 4, 2, 6, hide); q.rect(x - 1.5, y - 6, 3, 2, gold)
    }
    const ear = (q: Pixels, x: number, y: number, dir: number, tone: number) => {
      q.poly([[x, y - 3], [x + dir * 6, y - 6], [x + dir * 13, y - 11], [x + dir * 10, y - 2], [x + dir * 5, y + 3], [x, y + 3]], lit(moss, tone)); if (!back) q.poly([[x + dir * 2, y - 2], [x + dir * 10, y - 8], [x + dir * 7, y - 1], [x + dir * 3, y + 1]], lit(hex('#a8604e'), tone))
      for (const [u, v] of [[10, -2], [6, 2]]) q.line(x + dir * u, y + v, x + dir * (u + 2), y + v + 1, lit(moss, tone * 1.2))
    }
    const hx = cx + (side ? 2 : 0), hy = 14 + d
    const buckle = (q: Pixels, x: number, y: number) => { q.rect(x, y, 8, 7, gold); q.rect(x, y, 8, 1, lit(gold, 1.5)); q.rect(x + 7, y + 1, 1, 6, lit(gold, 0.7)); const g = ['0110', '1000', '1011', '1001', '0110']; g.forEach((row, j) => [...row].forEach((c, i) => { if (c === '1') q.rect(x + 2 + i, y + 1 + j, 1, 1, hex('#4a2a1c')) })) }
    if (side) {
      const w = [0, 2, 0, 3][step]
      boot(cx - 2 - s * 4, s < 0 ? 2 : 0, 0.7); boot(cx - 1 + s * 4, s > 0 ? 1 : 0)
      arm(p, [cx + 3, top + 3], [cx + 7, top + 8], [cx + 11, top + 7], 0.7)
      p.poly([[cx - 5, top], [cx + 4, top], [cx + 6, top + 9], [cx + 7 + s, foot - 5], [cx - 6 + s, foot - 5], [cx - 5, top + 9]], cloth(cx - 6, cx + 8)); for (let i = 0; i < 4; i++) p.rect(cx - 5 + s + i * 3, foot - 5, 2, 1, lit(lilac, 0.75))
      p.rect(cx - 5, top + 9, 11, 3, hide); p.rect(cx + 4, top + 8, 3, 5, gold); p.rect(cx + 5, top + 9, 1, 3, hide)
      // The cape goes out behind him, further at each stride.
      before(p, q => { q.poly([[cx - 1, top - 1], [cx + 2, top + 1], [cx - 3, top + 9], [cx - 5, foot - 4], [cx - 9 - w, foot - 2 - w], [cx - 13 - w * 2, foot - 4 - w], [cx - 9 - w, top + 9], [cx - 5, top + 1]], (x, y) => { const t = (x - cx + 5 + (y - top) * 0.3) / 3; return Math.floor(t + 40) % 2 ? lit(red, 0.72) : red }) })
      p.rect(cx - 2, top - 1, 7, 2, gold); p.rect(cx + 1, top - 1, 3, 3, lit(gold, 1.3))
      before(p, q => { sword(q, cx + 12, top + 8); arm(q, [cx + 1, top + 4], [cx + 4, top + 10], [cx + 11.5, top + 6]) })
      before(p, q => {
        orb(q, hx, hy, 7, 7.4, moss); q.poly([[hx + 1, hy + 3], [hx + 8, hy + 3], [hx + 7, hy + 8], [hx + 2, hy + 7]], moss)
        q.poly([[hx + 5, hy - 2], [hx + 9, hy + 1], [hx + 12, hy + 3], [hx + 10, hy + 5], [hx + 5, hy + 3]], lit(moss, 1.2)); q.rect(hx + 9, hy + 4, 2, 1, lit(moss, 0.6))
        q.rect(hx + 2, hy - 2, 4, 3, hex('#ffe066')); q.rect(hx + 4, hy - 1, 2, 2, INK); q.line(hx + 1, hy - 4, hx + 7, hy - 2, lit(moss, 0.4), 2); q.line(hx + 3, hy + 6, hx + 8, hy + 5, lit(moss, 0.35)); q.rect(hx + 6, hy + 3, 1, 3, WHITE); q.rect(hx + 3, hy + 4, 1, 2, WHITE)
        for (const [u, k] of [[-3, 3], [0, 4], [3, 3]]) q.line(hx + u, hy - 7, hx + u - 1, hy - 7 - k, lit(moss, 0.55))
      })
      before(p, q => { q.poly([[hx - 1, hy - 2], [hx - 5, hy - 6], [hx - 14, hy - 9], [hx - 10, hy - 1], [hx - 5, hy + 4], [hx - 1, hy + 3]], moss); q.poly([[hx - 2, hy - 1], [hx - 11, hy - 7], [hx - 8, hy - 1], [hx - 4, hy + 2]], hex('#a8604e')); q.rect(hx - 6, hy + 3, 2, 3, gold); q.line(hx - 9, hy, hx - 12, hy + 1, moss) })
      return
    }
    const sway = s * 1.5
    const cape: Fill = (x, y) => { const t = Math.floor(((x - cx - ((y - top) * sway) / 22) / (1 + (y - top) * 0.02)) / 3 + 40); return t % 2 ? lit(red, 0.7) : t % 4 ? red : lit(red, 1.12) }
    if (!back) p.poly([[cx - 8, top], [cx + 8, top], [cx + 13 + sway, foot - 2], [cx - 13 + sway, foot - 2]], cape)
    boot(cx - 6, s > 0 ? 2 : 0); boot(cx + 2, s < 0 ? 2 : 0, 0.8)
    p.poly([[cx - 7, top], [cx + 7, top], [cx + 7, top + 9], [cx + 9, foot - 5], [cx - 9, foot - 5], [cx - 7, top + 9]], cloth(cx - 9, cx + 9)); for (let i = 0; i < 6; i++) p.rect(cx - 8 + i * 3, foot - 5, 2, 1 + (i % 2), i > 3 ? lit(lilac, 0.62) : lit(lilac, 0.85))
    const hold = (q: Pixels) => { sword(q, cx - e * 13, top + 8 + (back ? 0 : s)); arm(q, [cx - e * 7, top + 3], [cx - e * 11, top + 8], [cx - e * 13, top + 6 + (back ? 0 : s)], back ? 0.8 : 1) }
    const hip = (q: Pixels) => arm(q, [cx + e * 7, top + 3], [cx + e * 13, top + 8], [cx + e * 8, top + 11], back ? 1 : 0.82)
    if (back) {
      hold(p); hip(p)
      before(p, q => { q.poly([[cx - 8, top], [cx + 8, top], [cx + 12 + sway, foot - 2], [cx + 5 + sway, foot - 1], [cx + sway, foot - 3], [cx - 6 + sway, foot - 1], [cx - 12 + sway, foot - 3]], cape); for (const [u, v] of [[-5, 12], [4, 16]]) { q.rect(cx + u, top + v, 2, 2, lilac); q.set(cx + u + 2, top + v + 1, lit(red, 0.5)) } })
      p.rect(cx - 7, top - 1, 14, 2, gold)
    } else {
      p.rect(cx - 7, top + 9, 14, 4, hide); p.rect(cx - 7, top + 9, 14, 1, lit(hide, 1.4)); for (const [u, v] of [[2, 4], [4, 5], [3, 6]]) p.rect(cx + u, top + v, 1, 2, hex('#4a3a58'))
      before(p, q => { buckle(q, cx - 4, top + 7) })
      p.poly([[cx - 9, top], [cx - 3, top], [cx - 7, top + 5]], red); p.poly([[cx + 9, top], [cx + 3, top], [cx + 7, top + 5]], lit(red, 0.75)); p.rect(cx - 6, top - 1, 12, 2, gold); for (const u of [-6, 4]) p.rect(cx + u, top - 1, 3, 3, lit(gold, 1.3))
      before(p, hip); before(p, hold)
    }
    before(p, q => {
      ear(q, hx - 5, hy, -1, 1); ear(q, hx + 4, hy, 1, 0.82)
    })
    before(p, q => {
      orb(q, hx, hy, 7.6, 7.4, moss)
      for (const [u, k] of [[-4, 2], [-1, 4], [2, 3], [4, 2]]) q.line(hx + u, hy - 6, hx + u * 1.3, hy - 7 - k, lit(moss, 0.55))
      if (back) { q.line(hx - 3, hy + 3, hx + 2, hy + 3, lit(moss, 0.7)); q.line(hx - 2, hy + 5, hx + 1, hy + 5, lit(moss, 0.7)); return }
      q.poly([[hx - 5, hy + 3], [hx + 5, hy + 3], [hx + 3, hy + 9], [hx - 3, hy + 9]], moss); q.rect(hx - 2, hy + 8, 4, 1, lit(moss, 0.7))
      q.rect(hx - 6, hy - 1, 4, 3, hex('#ffe066')); q.rect(hx + 2, hy - 1, 4, 3, hex('#ffe066')); q.rect(hx - 4, hy, 2, 2, INK); q.rect(hx + 2, hy, 2, 2, INK)
      q.line(hx - 7, hy - 4, hx - 2, hy - 1, lit(moss, 0.4), 2); q.line(hx + 6, hy - 4, hx + 1, hy - 1, lit(moss, 0.4), 2)
      q.rect(hx - 1, hy, 2, 4, lit(moss, 1.25)); q.rect(hx - 2, hy + 3, 4, 2, lit(moss, 1.25)); q.set(hx - 2, hy + 5, lit(moss, 0.5)); q.set(hx + 1, hy + 5, lit(moss, 0.5))
      q.rect(hx - 4, hy + 6, 8, 1, lit(moss, 0.35)); q.rect(hx - 4, hy + 4, 1, 3, WHITE); q.rect(hx + 3, hy + 4, 1, 3, WHITE)
    })
    p.rect(back ? hx - 12 : hx + 10, hy + 1, 2, 3, gold)
  } },

  /** A lynx of lilac light, tufts on its ears and a great ruff, on paws far too big for it; it never quite touches the ground. */
  spectralLynx: { w: 74, h: 52, body: 33, glow: 0.4, spark(p, view, step) {
    // A thin light all around it, and what it leaves behind where it was.
    const halo = hex('#b48cf0'), on = new Uint8Array(p.w * p.h); for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) on[y * p.w + x] = p.solid(x, y) ? 1 : 0
    for (let y = 1; y < p.h - 1; y++) for (let x = 1; x < p.w - 1; x++) if (!on[y * p.w + x] && (on[y * p.w + x + 1] || on[y * p.w + x - 1] || on[(y + 1) * p.w + x] || on[(y - 1) * p.w + x])) p.set(x, y, halo)
    const wisps: Pt[] = view === 'side' ? [[6, 34], [3, 26], [9, 42], [5, 18]] : [[12, 36], [60, 32], [15, 20], [57, 44]]
    wisps.forEach(([x, y], i) => { const k = (step + i) % 4; if (k < 3) p.rect(x - (view === 'side' ? k : 0), y - k * 2, k ? 1 : 2, k ? 1 : 2, k ? halo : hex('#ead8ff')) })
  }, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 37, foot = 48, s = legs(step), d = sink(step)
    const fur = hex('#c6a6ee'), deep = hex('#9270cc'), pale = hex('#ecdcff'), dark = hex('#5f4596'), amber = hex('#ffb03c')
    const coat = (x: number, y: number, c: RGB): RGB => { const X = Math.floor(x), Y = Math.floor(y), row = Math.floor(Y / 5), k = (X + row * 4 + (row % 3) * 3) % 9, h = Y % 5; return (h === 1 && (k === 1 || k === 2)) || (h === 2 && (k === 2 || k === 3)) ? lit(c, 0.72) : c }
    const paw = (q: Pixels, x: number, y: number, tone = 1, rx = 4.6) => { orb(q, x, y, rx, 3, lit(pale, tone)); if (back) return; for (const k of side ? [1, 3] : [-2, 1]) q.rect(x + k - 0.5, y, 1, 3, lit(deep, tone)); for (const k of side ? [2, 4] : [-3, 0, 3]) q.rect(x + k - 0.5, y + 2, 1, 2, WHITE) }
    const ear = (q: Pixels, x: number, y: number, lean: number, inside: boolean) => { q.poly([[x - 3.6, y + 3], [x + lean, y - 7], [x + 3.6, y + 3]], fur); if (inside) q.poly([[x - 1.6, y + 3], [x + lean * 0.8, y - 3], [x + 1.6, y + 3]], dark); q.line(x + lean, y - 6, x + lean * 1.6, y - 10, dark); q.line(x + lean + 1, y - 5, x + lean * 1.6 + 1, y - 7, dark) }
    if (side) {
      // At a bound: gathered, and then all stretched out.
      const at = [[2, -1, -1, 2], [9, 6, -8, -5], [1, -2, 1, -2], [-5, -8, 7, 9]][step], up = [0, -2, 0, 1][step], lift = [[0, 0, 0, 0], [3, 1, 0, 2], [0, 0, 0, 0], [0, 2, 3, 1]][step], ry = 24 + up
      const fore = (q: Pixels, k: number, h: number, tone: number) => { const x = 47 + k; tube(q, [[46, ry + 5, 5.4], [46 + k * 0.5, 36 + up * 0.5, 3.8], [x, foot - 4 - h, 3]], lit(fur, tone), coat); paw(q, x + 2, foot - 3 - h, tone) }
      const hind = (q: Pixels, k: number, h: number, tone: number) => { const x = 18 + k; tube(q, [[20, ry + 1, 7.8], [21 + k * 0.5, 34, 4.6], [15 + k * 0.8, 39 - h * 0.5, 3], [x, foot - 4 - h, 2.8]], lit(fur, tone), coat); paw(q, x + 2, foot - 3 - h, tone) }
      fore(p, at[1], lift[1], 0.72); hind(p, at[2], lift[2], 0.72)
      tube(p, [[16, ry - 5, 3], [11, ry - 9 - d, 2.8], [10, ry - 12 - d, 2.4]], fur); orb(p, 10, ry - 13 - d, 2.4, 2.2, dark)
      tube(p, smooth([[19, ry - 3, 8.6], [27, ry - 1.5, 7.8], [35, ry + 0.5, 7.4], [46, ry - 1, 8.8]], 6), fur, coat); p.line(29, ry + 8, 41, ry + 8, pale, 2)
      before(p, q => hind(q, at[3], lift[3], 1)); before(p, q => fore(q, at[0], lift[0], 1))
      const hx = 55 + (step === 1 ? 2 : 0), hy = 18 + up + d
      before(p, q => {
        ear(q, hx + 2, hy - 6, -1, false)
        q.poly([[hx - 6, hy - 3], [hx + 2, hy - 2], [hx + 3, hy + 6], [hx + 1, hy + 13], [hx - 2, hy + 9], [hx - 4, hy + 13], [hx - 6, hy + 8], [hx - 10, hy + 9], [hx - 9, hy + 3], [hx - 11, hy + 1]], (x, y) => ((x * 2 + y) % 5 < 2 ? fur : pale))
        orb(q, hx, hy, 7.6, 7, fur); orb(q, hx + 6, hy + 3, 4, 3.4, pale); ear(q, hx - 4, hy - 5, -2, true)
        q.rect(hx + 9, hy + 1, 2, 2, hex('#e07aa8')); q.line(hx + 5, hy + 5, hx + 9, hy + 5, dark); q.rect(hx + 8, hy + 6, 1, 2, WHITE); q.rect(hx + 2, hy - 2, 3, 3, amber); q.rect(hx + 4, hy - 2, 1, 3, INK); q.line(hx + 1, hy - 4, hx + 5, hy - 3, dark); q.line(hx - 3, hy - 1, hx, hy, deep); q.line(hx - 3, hy + 2, hx, hy + 2, deep)
        q.line(hx + 4, hy + 4, hx - 1, hy + 6, WHITE); q.line(hx + 4, hy + 3, hx - 2, hy + 3, WHITE)
      })
      return
    }
    if (back) {
      const hy = 15 + d
      ear(p, cx - 7, hy - 4, -2, false); ear(p, cx + 7, hy - 4, 2, false); orb(p, cx, hy, 9, 7.4, fur); p.poly([[cx - 9, hy], [cx - 13, hy + 7], [cx - 6, hy + 7]], pale); p.poly([[cx + 9, hy], [cx + 13, hy + 7], [cx + 6, hy + 7]], lit(pale, 0.8))
      for (const k of [-1, 1]) { const h = s * k > 0 ? 2 : 0; tube(p, [[cx + k * 8, 34, 4], [cx + k * 9, foot - 5 - h, 3]], lit(fur, 0.75)); paw(p, cx + k * 9, foot - 3 - h, 0.75) }
      before(p, q => { const f = ball(fur, cx, 30, 11, 12) as (x: number, y: number) => RGB; q.ellipse(cx, 30 + d, 11, 12, (x, y) => coat(x, y, f(x, y))); q.line(cx, 20 + d, cx, 26 + d, deep) })
      before(p, q => { for (const k of [-1, 1]) { const h = s * k < 0 ? 2 : 0; tube(q, [[cx + k * 7, 34 + d, 6], [cx + k * 8, foot - 6 - h, 3.6]], lit(fur, k < 0 ? 1.06 : 0.86), coat); paw(q, cx + k * 8, foot - 3 - h, k < 0 ? 1 : 0.86) } })
      before(p, q => { tube(q, [[cx, 30 + d, 3], [cx + s * 2, 24 + d, 2.8]], pale); orb(q, cx + s * 2, 22 + d, 2.6, 2.4, dark) })
      return
    }
    const hy = 19 + d
    for (const k of [-1, 1]) { const h = s * k > 0 ? 2 : 0; tube(p, [[cx + k * 9, 36, 5.6], [cx + k * 12, foot - 6 - h, 3.4]], lit(fur, 0.7), coat); paw(p, cx + k * 11.5, foot - 3 - h, 0.72) }
    orb(p, cx, 29 + d, 11.5, 11, lit(fur, 0.8)); tube(p, [[cx + 9, 18 + d, 2.4], [cx + 14 + s, 12, 2.4]], fur); orb(p, cx + 15 + s, 11, 2.4, 2.2, dark)
    before(p, q => { for (const k of [-1, 1]) { const h = s * k < 0 ? 4 : 0; tube(q, [[cx + k * 5, 32 + d, 5], [cx + k * 6, foot - 5 - h, 3.8]], lit(fur, k < 0 ? 1.04 : 0.88), coat); paw(q, cx + k * 6, foot - 3 - h, k < 0 ? 1 : 0.88, 5.2) } })
    before(p, q => { q.poly([[cx - 9, 28 + d], [cx + 9, 28 + d], [cx + 5, 35 + d], [cx + 3, 33 + d], [cx, 40 + d], [cx - 3, 33 + d], [cx - 5, 35 + d]], (x, y) => ((x + y * 2) % 5 < 2 ? fur : pale)) })
    before(p, q => {
      ear(q, cx - 8, hy - 6, -2, true); ear(q, cx + 7, hy - 6, 2, true)
      q.poly([[cx - 9, hy - 2], [cx - 15, hy + 3], [cx - 12, hy + 5], [cx - 14, hy + 9], [cx - 9, hy + 9], [cx - 8, hy + 13], [cx, hy + 9], [cx + 8, hy + 13], [cx + 9, hy + 9], [cx + 14, hy + 9], [cx + 12, hy + 5], [cx + 15, hy + 3], [cx + 9, hy - 2]], (x, y) => (Math.abs(x - cx) * 2 + y) % 6 < 2 ? deep : x > cx + 5 ? lit(pale, 0.86) : pale)
      orb(q, cx, hy, 10, 8.4, fur); for (const u of [-3, 0, 3]) q.line(cx + u - (u > 0 ? 1 : 0), hy - 8, cx + u * 0.7, hy - 4, deep)
      orb(q, cx - 2.6, hy + 4, 3.6, 3, pale); orb(q, cx + 2.6, hy + 4, 3.6, 3, pale); q.rect(cx - 2, hy + 1, 4, 2, hex('#e07aa8')); q.rect(cx - 0.5, hy + 3, 1, 2, dark); q.line(cx - 4, hy + 6, cx - 1, hy + 5, dark); q.line(cx + 3, hy + 6, cx, hy + 5, dark); q.rect(cx - 3, hy + 6, 1, 2, WHITE); q.rect(cx + 2, hy + 6, 1, 2, WHITE)
      for (const k of [-1, 1]) { const x = cx + (k < 0 ? -8 : 4); q.rect(x, hy - 2, 4, 3, amber); q.rect(x + (k < 0 ? 2 : 1), hy - 2, 1, 3, INK); q.line(x + (k < 0 ? -1 : 4), hy - 4, x + (k < 0 ? 3 : 0), hy - 2, dark); q.line(cx + k * 5, hy + 4, cx + k * 11, hy + 3, WHITE); q.line(cx + k * 5, hy + 5, cx + k * 11, hy + 6, WHITE) }
    })
  } },

  /** A rusty kettle of a machine on iron spider's legs, with somebody pale looking out of the front of it, more arms than anybody could need, and blue lightning between its stacks. */
  phyrexianRager: { w: 76, h: 64, body: 39, spark(p, view, step) {
    const [a, b] = stacks(view, step), n = 6, volt = hex('#8fd4ff'); let was = a
    for (let i = 1; i <= n; i++) { const t = i / n, to: Pt = i === n ? b : [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t - Math.sin(t * 3.1) * 2.6 + (((i * 5 + step * 3) % 4) - 1.5) * 1.5]; p.line(was[0], Math.max(1, was[1]), to[0], Math.max(1, to[1]), i % 2 ? WHITE : volt); was = to }
    for (const [x, y] of [a, b]) p.rect(x - 1, y - 1, 3, 2, step % 2 ? WHITE : volt)
  }, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 38, foot = 61, s = legs(step), d = sink(step), e = back ? -1 : 1
    const rust = hex('#b85a2c'), iron = hex('#5a5e70'), flesh = hex('#d39a6c'), plum = hex('#a878b8'), skull = hex('#eadfce')
    const metal = (x: number, y: number, c: RGB): RGB => { const X = Math.floor(x), Y = Math.floor(y), k = (X * 5 + Y * 11) % 31; return k < 2 ? lit(c, 0.72) : k === 9 ? lit(c, 1.3) : c }
    const claws = (q: Pixels, x: number, y: number, way: number, f: RGB, long = 8) => { orb(q, x, y, 3, 3, f); for (const k of [-38, 0, 38]) horn(q, x + Math.cos(deg(way + k)) * 2, y + Math.sin(deg(way + k)) * 2, deg(way + k), long, 1.5, k ? -k / 50 : 0.3, f) }
    const big = (q: Pixels, a: Pt, b: Pt, c: Pt, way: number, tone = 1) => { tube(q, [[...a, 3.6], [...b, 3.4]], lit(rust, tone * 0.82), metal); tube(q, [[b[0], b[1], 4.4], [(b[0] + c[0]) / 2, (b[1] + c[1]) / 2, 4.8], [...c, 3]], lit(rust, tone * 0.95), metal); orb(q, b[0], b[1], 3, 3, lit(iron, tone)); claws(q, c[0], c[1], way, lit(iron, tone * 0.9)) }
    const leg = (q: Pixels, a: Pt, b: Pt, c: Pt, tone = 1) => { tube(q, [[...a, 2.6], [...b, 2.4], [c[0], c[1] - 3, 1.8]], lit(iron, tone)); orb(q, b[0], b[1], 3.6, 3.4, lit(iron, tone * 1.25)); q.poly([[c[0] - 4, foot + 1 + c[1] - foot], [c[0] + 4, c[1] + 1], [c[0] + 1, c[1] - 4], [c[0] - 1, c[1] - 4]], lit(iron, tone * 0.85)) }
    const stack = (q: Pixels, x: number, y: number, lean: number, long: number) => { for (let i = 0; i < long; i++) q.rect(x - 2 + lean * i, y + i, 5, 1, (u) => (u < x - 1 + lean * i ? lit(iron, 1.6) : i % 3 === 0 ? lit(iron, 0.55) : iron)); q.rect(x - 3, y, 7, 2, lit(iron, 1.3)) }
    /** Whoever is in there. */
    const inmate = (q: Pixels, x: number, y: number) => {
      q.ellipse(x, y, 6.4, 6.4, hex('#331720')); orb(q, x + (side ? 1 : 0), y, 4.6, 5, skull)
      if (side) { q.rect(x + 2, y - 2, 2, 2, INK); q.set(x + 3, y - 2, hex('#7fe0ff')); q.rect(x + 2, y + 2, 3, 1 + d, INK); q.set(x + 5, y, lit(skull, 0.8)) } else { q.rect(x - 3, y - 2, 2, 2, INK); q.rect(x + 1, y - 2, 2, 2, INK); q.set(x - 2, y - 2, hex('#7fe0ff')); q.set(x + 2, y - 2, hex('#7fe0ff')); q.rect(x - 1, y + 1, 2, 2 + d, INK); q.line(x - 4, y - 4, x - 2, y - 3, lit(skull, 0.6)); q.line(x + 3, y - 4, x + 1, y - 3, lit(skull, 0.6)) }
      for (const k of [-3, 0, 3]) q.line(x + k, y - 7, x + k * 0.8, y - 5, iron)
    }
    const kettle = (q: Pixels, x: number, y: number) => {
      const f = ball(rust, x, y, 15, 16) as (x: number, y: number) => RGB
      q.ellipse(x, y, 15, 16, (u, v) => { const w = (u + 0.5 - x) / Math.sqrt(Math.max(0.05, 1 - ((v + 0.5 - y) / 16) ** 2)); return metal(u, v, Math.abs(w - (back ? 7 : -7)) < 0.7 || Math.abs(w - (back ? -5 : 9)) < 0.7 ? lit(f(u, v), 0.62) : f(u, v)) })
      q.poly([[x - 15.4, y + 4], [x + 15.4, y + 4], [x + 14.6, y + 8], [x - 14.6, y + 8]], (u, v) => (v > y + 7 ? lit(rust, 0.45) : u % 5 === 0 ? hex('#ffcf8a') : u > x + 7 ? lit(rust, 0.8) : lit(rust, 1.25)))
    }
    const hull = (q: Pixels, x: number, y: number) => { for (const k of [-9, -4, 4, 9]) horn(q, x + k, y + 3, deg(90 - k * 3), 6, 1.6, 0, lit(iron, 0.8)); orb(q, x, y, 11, 4.4, lit(rust, 0.85)); q.ellipse(x, y - 2, 10, 2, lit(rust, 1.2)); q.ellipse(x, y - 2, 7, 1.2, hex('#331720')); for (const k of [-8, -3, 2, 7]) q.set(x + k, y + 1, hex('#ffcf8a')) }
    const waist = (q: Pixels, x: number, y0: number, y1: number) => { tube(q, [[x, y0, 3], [x, y1, 2.6]], flesh); for (let y = y0; y < y1; y += 3) q.rect(x - 3, y, 6, 1, iron); q.line(x - 4, y0, x - 3, y1, lit(iron, 1.3)); q.line(x + 4, y0, x + 3, y1, lit(iron, 0.7)) }
    if (side) {
      const bx = 31, by = 24 + d
      leg(p, [38, 49], [51 + s * 2, 45], [55 + s * 5, foot - (s < 0 ? 0 : 2)], 0.66); leg(p, [30, 49], [21 - s * 2, 46], [19 - s * 5, foot - (s > 0 ? 0 : 2)], 0.66)
      big(p, [38, 32 + d], [48, 36 - s], [57, 29 - s * 2], -20, 0.66)
      waist(p, 35, 37 + d, 47); hull(p, 35, 49)
      // The hands of somebody else, further down.
      tube(p, [[36, 43, 2.4], [44, 48 + s, 2.2], [53, 45 + s, 1.6]], plum); for (const k of [-2, 0, 2]) p.line(53, 45 + s, 58, 44 + s + k, lit(plum, 1.2))
      before(p, q => { stack(q, 16, 9 + d, 0.5, 9); stack(q, 25, 4 + d, 0.3, 8); q.ellipse(33, 5 + d, 2.4, 2.4, iron); q.rect(32, 4 + d, 2, 2, hex('#2a2030')); kettle(q, bx, by) })
      before(p, q => inmate(q, bx + 11, by - 3))
      before(p, q => { tube(q, [[bx + 9, by + 11, 2], [bx + 18, by + 9 + s, 1.6]], skull); claws(q, bx + 20, by + 9 + s, 10, iron, 6) })
      before(p, q => { leg(q, [40, 51], [47 - s * 2, 47], [48 - s * 6, foot - (s > 0 ? 2 : 0)]) }); before(p, q => { leg(q, [28, 51], [22 + s * 2, 48], [23 + s * 6, foot - (s < 0 ? 2 : 0)]) })
      before(p, q => { tube(q, [[34, 42, 2.8], [41, 50 - s, 2.6], [50, 51 - s, 2]], flesh); for (const k of [-2, 0, 2]) q.line(51, 51 - s, 55, 51 - s + k, flesh) })
      before(p, q => big(q, [31, 32 + d], [40, 43 + s], [54, 38 + s * 2], 15))
      return
    }
    const by = 24 + d
    for (const k of [-1, 1]) leg(p, [cx + k * 8, 49], [cx + k * 16, 46], [cx + k * (18 + s * k), foot - 2 - (s * k > 0 ? 2 : 0)], 0.66)
    const arms = (q: Pixels) => { big(q, [cx - e * 13, 28 + d], [cx - e * 24, 34 + s], [cx - e * 28, 20 + s * 2], back ? -90 : -100, 1); big(q, [cx + e * 13, 28 + d], [cx + e * 25, 33 - s], [cx + e * 25, 46 - s * 2], 95, back ? 1 : 0.84) }
    const small = (q: Pixels) => { for (const k of [-1, 1]) { const y = 46 + s * k, f = k * e < 0 ? flesh : plum; tube(q, [[cx + k * 3, 43, 2.4], [cx + k * 11, y - 1, 2.2], [cx + k * (back ? 16 : 13), y + 6, 1.7]], f); for (const j of [-2, 0, 2]) q.line(cx + k * (back ? 16 : 13), y + 7, cx + k * (back ? 16 : 13) + j, y + 10, lit(f, 1.15)) } }
    if (back) { arms(p); small(p) }
    waist(p, cx - 0.5, 37 + d, 47); hull(p, cx, 49)
    before(p, q => { const [a, b] = stacks(view, step); stack(q, a[0], a[1] + 1, 0.2, 9); stack(q, b[0], b[1] + 1, -0.2, 9); q.ellipse(cx - e * 1, 6 + d, 2.4, 2.4, iron); q.rect(cx - e * 1 - 1, 5 + d, 2, 2, hex('#2a2030')); kettle(q, cx, by) })
    if (back) { before(p, q => { q.rect(cx - 6, by - 9, 12, 10, lit(iron, 0.9)); for (let i = 0; i < 4; i++) q.rect(cx - 5, by - 8 + i * 2.4, 10, 1, hex('#2a2030')); q.rect(cx - 6, by - 10, 12, 1, lit(iron, 1.5)) }) }
    else { before(p, q => inmate(q, cx, by - 4)); before(p, small) }
    before(p, q => { for (const k of [-1, 1]) leg(q, [cx + k * 6, 51], [cx + k * 11, 50], [cx + k * 11 - s, foot - (s * k < 0 ? 2 : 0)], k < 0 ? 1 : 0.86) })
    if (!back) { before(p, arms); before(p, q => { for (const k of [-1, 1]) horn(q, cx + k * 4, by + 13, deg(90 - k * 20), 7 + d, 1.8, k * 0.8, iron) }) }
  } },
} satisfies Record<string, Beast>
