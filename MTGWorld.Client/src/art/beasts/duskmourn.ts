import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, WHITE } from './tools.ts'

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
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 14): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1])
  return out
}
/** A rope, horn or tail along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** Long crooked fingers from a palm: `way` is where the middle one points, in radians, and each bends by `curl` at its knuckle. */
const fingers = (q: Pixels, x: number, y: number, way: number, spread: number, n: number, long: number, curl: number, f: RGB, tip: RGB, thick = 2.4) => {
  for (let i = 0; i < n; i++) {
    const a = way + (i - (n - 1) / 2) * spread, l = long * (1 - Math.abs(i - (n - 1) / 2) * 0.09), k: Pt = [x + Math.cos(a) * l * 0.5, y + Math.sin(a) * l * 0.5], b = a + curl, e: Pt = [k[0] + Math.cos(b) * l * 0.5, k[1] + Math.sin(b) * l * 0.5]
    bar(q, [x, y], k, thick, i % 2 ? lit(f, 0.88) : f, thick * 0.9); q.ellipse(k[0], k[1], thick * 0.5, thick * 0.5, f); bar(q, k, e, thick * 0.9, tip, 1)
  }
}

/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }

/** Duskmourn: House of Horror. */
export const DUSKMOURN = {
  /** The moth that is the house: huge ragged wings of bone gray, barred like a tiger and full of holes, a small white horned head with red eyes, two pairs of thin white arms, and for a skirt the front of the house itself, with four red windows, a red door alight and a stair curling down on either hand. */
  valgavoth: { w: 150, h: 112, body: 43, flies: true, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 75, d = sink(step), turn = [0.05, -0.05, 0.1, 0.2][step % 4], w = [0, 1.5, 0, -1.5][step % 4]
    const bone = hex('#e9e4d6'), ash = hex('#b9b2a8'), gray = hex('#8c8480'), dusk = hex('#5f5658'), bar0 = hex('#332c33'), pit = hex('#2b2023'), red = hex('#e2303a'), hot = hex('#ff8d84'), wine = hex('#8c1a2a')
    const wing = (x: number, y: number, o: number, sx: number, rot: number, k: number) => {
      const at = ([u, v]: Pt): Pt => { const c = Math.cos(rot), s = Math.sin(rot), a = u * sx; return [x + o * (a * c - v * s), y + a * s + v * c] }
      const skin = (n: number): Fill => (u, v) => {
        const a0 = (u + 0.5 - x) * o, b0 = v + 0.5 - y, c = Math.cos(-rot), s = Math.sin(-rot), a = (a0 * c - b0 * s) / sx, b = a0 * s + b0 * c, r = Math.hypot(a, b), g = Math.atan2(b, a), rib = Math.sin(g * n + Math.sin(r * 0.07) * 1.1)
        if (r > 21 && r < 56 && Math.sin(r * 0.62 + Math.cos(g * n) * 1.3) > 0.72 && Math.sin(g * n * 0.5 + 0.6) > -0.35) return lit(bar0, k)
        return lit(rib > 0.72 ? bone : rib > -0.25 ? ash : rib > -0.8 ? gray : dusk, k * (r > 54 ? 0.84 : 1))
      }
      // What grows out past the edge: long bare feelers.
      const feel = (...l: Pt[]) => before(p, q => rope(q, l.map(at), 3.4, 1.1, t => lit(t < 0.5 ? gray : ash, k)))
      feel([30, -24], [46, -30 + w * 0.4], [57, -28], [64, -31 + w * 0.5]); feel([46, -16], [58, -19 - w * 0.5], [66, -14 + w]); feel([46, 2], [57, 2], [63, 9 + w], [68, 7])
      feel([40, 18], [50, 21], [54, 30 + w], [61, 31]); feel([30, 30], [37, 38], [36, 46 - w], [42, 50]); feel([12, -16], [13, -24], [8, -29 + w * 0.5], [12, -33])
      const hole = (q: Pixels, u: number, v: number, rx: number, ry: number) => { const [a, b] = at([u, v]); for (let j = Math.floor(b - ry); j <= b + ry; j++) for (let i = Math.floor(a - rx); i <= a + rx; i++) if (((i + 0.5 - a) / rx) ** 2 + ((j + 0.5 - b) / ry) ** 2 <= 1) q.set(i, j, pit) }
      before(p, q => { q.poly(([[0, 2], [20, 3], [38, 5], [50, 12], [45, 18], [49, 27], [40, 28], [39, 38], [29, 36], [22, 42], [15, 30], [5, 16]] as Pt[]).map(at), skin(15)); hole(q, 38, 21, 3.4 * sx, 2.6); hole(q, 27, 29, 2.6 * sx, 3) })
      before(p, q => { q.poly(([[0, 4], [0, -4], [7, -13], [18, -21], [32, -27], [50, -29], [60, -27], [53, -20], [60, -13], [52, -8], [57, 1], [47, 3], [44, 10], [32, 8], [16, 9]] as Pt[]).map(at), skin(13)); rope(q, ([[0, -3], [7, -13], [18, -21], [32, -27], [58, -28]] as Pt[]).map(at), 4.5, 1.6, lit(bone, k)); hole(q, 47, -22, 3.6 * sx, 2.4); hole(q, 50, -2, 3 * sx, 2.6); hole(q, 22, -15, 3 * sx, 2.2) })
    }
    const ember = (q: Pixels, x: number, y: number, rx: number, ry: number) => { q.ellipse(x, y, rx + 1.3, ry + 1.3, pit); q.ellipse(x, y, rx, ry, red); q.ellipse(x - 0.3, y - ry * 0.25, rx * 0.5, ry * 0.45, hot) }
    const stair = (at: Pt[], k = 1) => before(p, q => {
      // Treads one below the other, each with its dark riser, between two pale rails.
      const c = curve(at, 20), y0 = Math.round(c[0][1]), y1 = Math.round(c[c.length - 1][1])
      for (let v = y0; v <= y1; v++) { const [x] = c.reduce((a, b) => (Math.abs(b[1] - v) < Math.abs(a[1] - v) ? b : a)), r = 3 + ((v - y0) / (y1 - y0)) * 5; q.rect(Math.round(x - r), v, Math.round(r * 2), 1, lit((v - y0) % 3 === 2 ? dusk : (v - y0) % 3 ? gray : bone, k)); q.rect(Math.round(x - r), v, 2, 1, lit(ash, k)); q.rect(Math.round(x + r) - 2, v, 2, 1, lit(ash, k * 0.85)) }
    })
    const arm = (at: Pt[], way: number, k = 1) => before(p, q => { limb(q, at, 3.8, lit(bone, k), 2.6); const [x, y] = at[at.length - 1]; fingers(q, x, y, way, 0.5, 4, 7, 0.5, lit(bone, k), lit(ash, k), 1.8) })
    const house = (x: number): Fill => (u, v) => { const k = Math.sin((u - x) * (26 / (8 + (v - 50) * 0.5)) + Math.sin(v * 0.16) * 1.4); return k > 0.62 ? ash : k > -0.5 ? gray : dusk }
    const y = d
    if (side) {
      const x = 84
      wing(x - 7, 36 + y, -1, 0.86, turn + 0.34, 0.62)
      before(p, q => q.poly([[x - 4, 48 + y], [x + 4, 48 + y], [x + 9, 62], [x + 11, 80], [x + 16, 102], [x + 12, 107], [x - 22, 107], [x - 17, 92], [x - 11, 78], [x - 8, 62]], house(x - 3)))
      before(p, q => { for (const [a, b, r] of [[-9, 84, 3], [-12, 97, 3.4], [-2, 92, 2.6]]) q.ellipse(x + a, b, r, r * 1.3, pit); ember(q, x + 4, 62, 2, 4); ember(q, x + 5, 74, 2, 4) })
      before(p, q => { q.poly([[x + 7, 106], [x + 6, 88], [x + 9, 82], [x + 13, 86], [x + 16, 106]], wine); q.poly([[x + 9, 105], [x + 8, 89], [x + 10, 85], [x + 12, 88], [x + 14, 105]], red); q.poly([[x + 10, 104], [x + 10, 92], [x + 12, 92], [x + 13, 104]], hot) })
      stair([[x + 15, 94], [x + 20, 100], [x + 27, 107]]); stair([[x - 4, 72], [x - 10, 84], [x - 5, 96], [x + 3, 107]])
      arm([[x + 3, 38 + y], [x + 10, 44 + y], [x + 17, 40 + y + w * 0.6]], 0.3, 0.72); arm([[x + 2, 45 + y], [x + 8, 52 + y], [x + 14, 51 + y]], 0.8, 0.72)
      before(p, q => { q.poly([[x - 6, 29 + y], [x + 4, 29 + y], [x + 7, 37 + y], [x + 4, 50 + y], [x - 3, 50 + y], [x - 7, 38 + y]], round(x, 38, 8, 12, bone, ash, gray)); for (const v of [33, 37, 41]) q.line(x, v + y, x + 5, v + 1 + y, red, 2) })
      wing(x - 5, 36 + y, -1, 0.86, turn, 1)
      arm([[x - 1, 38 + y], [x + 5, 47 + y], [x + 14, 44 + y - w * 0.6]], 0.5); arm([[x, 45 + y], [x + 5, 55 + y], [x + 12, 56 + y]], 1)
      const hx = x + 1, hy = 21 + y
      before(p, q => { rope(q, [[hx - 3, hy - 3], [hx - 9, hy - 8], [hx - 9, hy - 15], [hx - 3, hy - 19]], 5, 1.2, ash); for (const [a, b] of [[-3, -12], [1, -14], [5, -11]]) bar(q, [hx + a * 0.6, hy - 4], [hx + a, hy + b], 4, bone, 1) })
      before(p, q => { q.poly([[hx - 5, hy - 6], [hx + 4, hy - 7], [hx + 9, hy - 1], [hx + 8, hy + 3], [hx + 12, hy + 8], [hx + 5, hy + 9], [hx - 2, hy + 9], [hx - 6, hy + 3]], round(hx + 1, hy + 1, 8, 9, bone, bone, ash)); q.poly([[hx + 1, hy - 1], [hx + 7, hy + 1], [hx + 6, hy + 3], [hx + 2, hy + 2]], red); q.set(hx + 5, hy + 1, WHITE); q.line(hx + 2, hy - 5, hx + 4, hy - 4, red, 2); q.line(hx + 3, hy + 6, hx + 9, hy + 6, dusk) })
      before(p, q => rope(q, [[hx + 1, hy - 4], [hx - 5, hy - 9], [hx - 4, hy - 16], [hx + 3, hy - 18]], 5, 1.2, bone)); return
    }
    for (const o of [-1, 1]) wing(cx + o * 4, 36 + y, o, 1, turn, o * (back ? -1 : 1) > 0 ? 0.88 : 1)
    before(p, q => q.poly([[cx - 4, 48 + y], [cx + 4, 48 + y], [cx + 13, 60], [cx + 15, 76], [cx + 23, 94], [cx + 27, 107], [cx - 27, 107], [cx - 23, 94], [cx - 15, 76], [cx - 13, 60]], house(cx)))
    before(p, q => { for (const o of [-1, 1]) for (const [a, b, r] of [[16, 84, 2.6], [18, 96, 3.2], ...(back ? [[7, 66, 2.6], [8, 80, 3.2], [6, 95, 3]] : [])]) q.ellipse(cx + o * a, b, r, r * 1.35, pit) })
    if (!back) {
      before(p, q => { for (const o of [-1, 1]) { ember(q, cx + o * 6, 61, 2.6, 4.2); ember(q, cx + o * 6, 73, 2.6, 4.2) } })
      before(p, q => { q.poly([[cx - 9, 101], [cx - 9, 89], [cx - 5, 82], [cx, 80], [cx + 5, 82], [cx + 9, 89], [cx + 9, 101]], wine); q.poly([[cx - 6, 101], [cx - 6, 90], [cx - 3, 85], [cx, 83], [cx + 3, 85], [cx + 6, 90], [cx + 6, 101]], red); q.poly([[cx - 3, 101], [cx - 3, 92], [cx, 88], [cx + 3, 92], [cx + 3, 101]], hot); q.rect(cx - 1, 93, 2, 8, hex('#fff0dc')) })
      before(p, q => { for (let i = 0; i < 4; i++) { q.rect(cx - 5 - i * 1.5, 100 + i * 2, 10 + i * 3, 1, bone); q.rect(cx - 5 - i * 1.5, 101 + i * 2, 10 + i * 3, 1, gray) } })
    }
    for (const o of [-1, 1]) stair([[cx + o * 12, 70], [cx + o * 21, 78], [cx + o * 23, 90], [cx + o * 29, 99], [cx + o * 38, 107]], o > 0 ? 0.88 : 1)
    if (!back) for (const o of [-1, 1]) { arm([[cx + o * 3, 44 + y], [cx + o * 9, 47 + y], [cx + o * 13, 53 + y]], Math.PI / 2 + o * 0.2, 0.85); arm([[cx + o * 5, 37 + y], [cx + o * 13, 41 + y - o * w * 0.4], [cx + o * 20, 47 + y - o * w * 0.8]], Math.PI / 2 - o * 0.7) }
    before(p, q => { q.poly([[cx - 6, 29 + y], [cx + 6, 29 + y], [cx + 8, 36 + y], [cx + 4, 51 + y], [cx - 4, 51 + y], [cx - 8, 36 + y]], round(cx, 39, 9, 12, bone, ash, gray)); if (back) for (let i = 0; i < 6; i++) q.rect(cx - 2, 29 + i * 4 + y, 4, 2, i % 2 ? bone : ash); else { for (const v of [32, 36, 40]) for (const o of [-1, 1]) q.line(cx + o * 3, v + 2 + y, cx + o * 6, v + y, red, 2); q.rect(cx - 1, 31 + y, 2, 18, bone); for (const v of [44, 47]) q.line(cx - 3, v + y, cx + 3, v + y, dusk) } })
    const hx = cx, hy = 21 + y
    before(p, q => { for (const o of [-1, 1]) rope(q, [[hx + o * 4, hy - 3], [hx + o * 11, hy - 6], [hx + o * 12, hy - 13], [hx + o * 7, hy - 18]], 5.4, 1.2, o > 0 ? ash : bone); for (const [a, b] of [[-4, -10], [4, -10], [0, -14]]) bar(q, [hx + a * 0.7, hy - 3], [hx + a, hy + b], 4.5, a > 0 ? ash : bone, 1) })
    before(p, q => { q.poly([[hx - 7, hy - 5], [hx, hy - 8], [hx + 7, hy - 5], [hx + 8, hy + 1], [hx + 4, hy + 6], [hx + 2, hy + 11], [hx - 2, hy + 11], [hx - 4, hy + 6], [hx - 8, hy + 1]], round(hx, hy, 9, 10, bone, bone, ash))
      if (back) { q.rect(hx - 1, hy - 6, 2, 15, ash); return }
      for (const o of [-1, 1]) { q.poly([[hx + o * 1.2, hy + 2], [hx + o * 7, hy - 2], [hx + o * 6, hy + 3], [hx + o * 3, hy + 4]], red); q.set(hx + (o > 0 ? 3 : -4), hy + 1, WHITE); q.poly([[hx + o * 1, hy - 3], [hx + o * 5, hy - 5], [hx + o * 2, hy - 1]], wine) } q.rect(hx - 1, hy - 5, 2, 3, red); q.line(hx - 2, hy + 7, hx + 1, hy + 7, dusk); q.rect(hx - 1, hy + 8, 2, 2, pit) })
    if (back) for (const o of [-1, 1]) arm([[cx + o * 6, 39 + y], [cx + o * 13, 44 + y], [cx + o * 18, 50 + y + o * w * 0.6]], Math.PI / 2 - o * 0.6, 0.8)
  }, spark(p, view, step) {
    if (view === 'back') return
    const x = view === 'side' ? 97 : 75, r = hex('#ff5a52'); for (let i = 0; i < 4; i++) { const k = (step * 3 + i * 5) % 12; p.set(x - 8 + ((i * 7 + step) % 17), 92 - k * 1.5, r) }
  } },

  /** Three heads on a neck like a chapel window: in the middle a crown of thorns over one great eye, and to each side the long skull of a deer. Under it bare ribs, four arms far too long with red-tipped fingers, and two thin legs, one always folded behind the other, as a dancer would. */
  overlordOfTheBalemurk: { w: 128, h: 118, body: 45, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 64, M = (u: number, y: number): Pt => [cx + e * u, y], d = sink(step), w = [0, 2, 0, -2][step % 4], W = (o: number) => (back ? Math.PI - o : o)
    const tan = hex('#a8977d'), pale = hex('#d3c5a6'), mud = hex('#6b5c50'), claw = hex('#a8553f'), rib = hex('#ece3cb'), hollow = hex('#2a1d24'), dusk = hex('#4b3e3b'), thorn = hex('#857462')
    const skin = (k = 1): Fill => (u, v) => lit(chance(Math.floor(u) * 7 + Math.floor(v) * 131) > 0.95 ? mud : Math.sin(u * 0.33 + v * 0.16) > 0.55 ? pale : Math.sin(u * 0.33 + v * 0.16) < -0.6 ? mix(tan, mud, 0.55) : tan, k)
    const knob = (q: Pixels, [x, y]: Pt, r: number, k: number) => q.ellipse(x, y, r, r, round(x, y, r, r, lit(rib, k * 0.95), lit(pale, k * 0.95), lit(tan, k)))
    const arm = (at: Pt[], way: number, curl: number, k = 1, long = 17, n = 4, spread = 0.34) => before(p, q => { const [x, y] = at[at.length - 1]; fingers(q, x, y, way, spread, n, long, curl, lit(tan, k), lit(claw, k), 2.6); limb(q, at, 6.4, skin(k), 4); knob(q, at[1], 3.8, k) })
    const leg = (at: Pt[], k: number, toe: Pt) => before(p, q => { limb(q, at, 8.6, skin(k), 4); const [x, y] = at[at.length - 1]; bar(q, [x, y], toe, 4, lit(tan, k), 1.2); bar(q, [x, y], [toe[0] + 3, toe[1] - 1], 2.2, lit(claw, k), 1); knob(q, at[1], 4.6, k) })
    const spikes = (at: [number, number, number, number][], k = 1) => before(p, q => { for (const [u, y, a, b] of at) bar(q, [u, y], [u + a, y + b], 5, lit(pale, k), 1) })
    // A deer's skull, its nose pointing along `o`.
    const deer = (x: number, y: number, o: number, k: number) => before(p, q => {
      q.poly([[x - o * 3, y - 6], [x + o * 5, y - 9], [x + o * 10, y - 6], [x + o * 14, y - 1], [x + o * 24, y], [x + o * 28, y + 3], [x + o * 25, y + 6], [x + o * 14, y + 5], [x + o * 8, y + 8], [x + o * 1, y + 8]], round(x + o * 10, y, 16, 8, lit(pale, k), lit(tan, k), lit(mud, k)))
      q.ellipse(x + o * 8, y - 2, 2.9, 2.7, hollow); q.rect(x + o * 8 - 1, y - 3, 2, 2, WHITE); q.line(x + o * 12, y + 3, x + o * 25, y + 4, hollow); q.rect(x + o * 23, y + 1, 2, 2, hollow); for (let i = 0; i < 4; i++) q.set(x + o * (14 + i * 3), y + 4, rib)
      bar(q, [x + o * 6, y - 7], [x + o * 12, y - 15], 3.4, lit(pale, k), 1)
    })
    const hy = 21 + d, by = 54 + d, py = 75 + d
    const neck = (x: number, wide: number) => before(p, q => { q.poly([[x - wide, 28 + d], [x + wide, 28 + d], [x + wide - 1, 35 + d], [x + wide + 1, 45 + d], [x - wide - 1, 45 + d], [x - wide + 1, 35 + d]], skin()); if (back) for (let i = 0; i < 4; i++) q.rect(x - 2, 29 + i * 4 + d, 4, 2, rib); else for (const u of side ? [1] : [-4, 1]) { q.rect(x + u, 32 + d, 3, 5, hollow); q.set(x + u + 1, 31 + d, hollow); q.rect(x + u, 39 + d, 3, 4, hollow) } q.line(x - wide, 37 + d, x + wide - 1, 37 + d, rib) })
    const cage = (x: number, rx: number) => before(p, q => { q.ellipse(x, by, rx, 12, hollow); for (let i = 0; i < 6; i++) { const y = by - 9 + i * 3.6, l = rx * Math.sqrt(Math.max(0, 1 - ((y - by) / 13) ** 2)); rope(q, side ? [[x - l + 1, y - 2], [x, y], [x + l - 1, y + 2.5]] : [[x - l + 1, y + 2], [x - l * 0.5, y + 0.4], [x, y - 1], [x + l * 0.5, y + 0.4], [x + l - 1, y + 2]], 1.7, 1.7, i % 2 ? pale : rib) } if (!side) q.rect(x - 1, by - 11, 2, 22, pale); else q.line(x - rx + 1, by - 7, x - rx + 2, by + 8, pale, 2) })
    const hips = (x: number, wide: number) => { before(p, q => { for (let i = 0; i < 4; i++) q.rect(x - 2, 64 + i * 3 + d, 5, 2, i % 2 ? pale : mud) }); spikes(side ? [[x - 6, py, -5, -9], [x, py - 1, -1, -9], [x + 6, py, 4, -8]] : [[x - 11, py, -3, -9], [x - 4, py, -1, -8], [x + 5, py, 2, -8], [x + 12, py, 4, -9]]); before(p, q => q.poly([[x - wide, py - 3], [x, py - 5], [x + wide, py - 3], [x + wide - 2, py + 5], [x, py + 8], [x - wide + 2, py + 5]], skin())) }
    const ground = 113
    if (side) {
      const x = 58
      arm([[x + 2, 47 + d], [x + 18, 40 + d], [x + 31, 45 + d + w * 0.5]], 0.9, 0.5, 0.62); arm([[x, 50 + d], [x + 17, 61 + d], [x + 30, 54 + d]], -0.2, -0.3, 0.62)
      const a = step === 0 ? 0 : step === 2 ? 1 : -1
      const stand = (k: number) => leg([[x - 1, py + 2], [x + 6, 94], [x, 107]], k, [x + 5, ground]), fold = (k: number) => leg([[x - 1, py + 2], [x + 17, 86], [x + 3, 97]], k, [x - 8, 100])
      if (a === 0) { stand(0.66) } else if (a === 1) { fold(0.66) } else leg([[x - 1, py + 2], [x - (step === 1 ? 2 : -14), 92], [x - (step === 1 ? 17 : -14), step === 1 ? 105 : 107]], 0.66, [x - (step === 1 ? 14 : -20), ground])
      hips(x, 9)
      if (a === 0) { fold(1) } else if (a === 1) { stand(1) } else leg([[x, py + 2], [x + (step === 1 ? 14 : -2), 92], [x + (step === 1 ? 14 : -17), step === 1 ? 107 : 105]], 1, [x + (step === 1 ? 20 : -14), ground])
      cage(x, 9); neck(x + 1, 5)
      const hx = x + 3
      spikes([[hx - 6, hy - 4, -7, -7], [hx - 2, hy - 7, -3, -11], [hx + 3, hy - 7, 2, -11], [hx + 7, hy - 4, 6, -8]])
      before(p, q => { q.ellipse(hx, hy, 10, 9, round(hx, hy, 11, 10, pale, tan, mud)); q.ellipse(hx + 7, hy - 1, 4, 5.4, rib); q.ellipse(hx + 9, hy - 1, 2, 3.4, hollow); q.set(hx + 9, hy - 3, WHITE) })
      // The near deer looks straight out at whoever is watching.
      before(p, q => { const u = hx - 5, v = hy + 5; for (const o of [-1, 1]) bar(q, [u + o * 3, v - 5], [u + o * 7, v - 10], 3, tan, 1); q.poly([[u - 5, v - 6], [u + 5, v - 6], [u + 6, v], [u + 3, v + 9], [u - 3, v + 9], [u - 6, v]], round(u, v, 7, 9, pale, tan, mud)); for (const o of [-4, 1]) { q.rect(u + o, v - 3, 3, 3, hollow); q.set(u + o + 1, v - 2, WHITE) } q.rect(u - 2, v + 5, 1, 2, hollow); q.rect(u + 1, v + 5, 1, 2, hollow) })
      arm([[x - 2, 48 + d], [x - 15, 60 + d], [x - 2, 66 + d]], 0.1, 0.4); arm([[x - 1, 48 + d], [x + 12, 63 + d], [x + 23, 47 + d - w]], -1.1, 0.25); return
    }
    const far = back ? 1 : 0.66
    // The pair of arms behind.
    const rear = (k: number) => { arm([M(8, 44 + d), M(27, 40 + d), M(37, 52 + d + w * 0.5)], W(1.4), back ? 0.4 : -0.4, k, 15); arm([M(-8, 44 + d), M(-26, 39 + d), M(-12, 46 + d)], W(0.4), 0.4, k, 10) }
    const cross = (k: number) => arm([M(9, 49 + d), M(36, 61 + d), M(15, 69 + d - w * 0.4)], W(Math.PI + 0.12), back ? 0.1 : -0.1, k, 26, 4, 0.3), wave = (k: number) => arm([M(-9, 49 + d), M(-34, 65 + d), M(-42, 46 + d)], W(-1.75 + w * 0.07), back ? 0.3 : -0.3, k, 20, 4, 0.4)
    if (back) { cross(0.66); wave(0.8) } else rear(0.66)
    const o = step === 0 ? 1 : step === 2 ? -1 : 0
    if (o) { leg([M(-o * 6, py + 2), M(-o * 28, 90), M(o * 6, 99)], far === 1 ? 0.8 : 0.78, M(o * 18, 97)); leg([M(o * 5, py + 2), M(o * 8, 93), M(0, 106)], 1, M(-o * 2, ground)) }
    else for (const k of [-1, 1]) { const up = (step === 1 ? k : -k) > 0 ? 5 : 0; leg([M(k * 6, py + 2), M(k * (up ? 24 : 15), 92 - up), M(k * (up ? 13 : 7), 107 - up)], k > 0 ? 0.88 : 1, M(k * (up ? 15 : 9), ground - up)) }
    hips(cx, 13); cage(cx, 12); if (back) rear(1)
    deer(...M(7, hy + 4), e, 0.84); deer(...M(-7, hy + 4), -e, 1)
    neck(cx, 6)
    spikes([[cx - 7, hy - 3, -9, -7], [cx - 4, hy - 6, -4, -11], [cx, hy - 7, 0, -12], [cx + 4, hy - 6, 4, -11], [cx + 7, hy - 3, 9, -7]])
    before(p, q => { q.ellipse(cx, hy, 11, 9.5, round(cx, hy, 12, 11, pale, tan, mud)); if (back) { for (const [a, b] of [[-5, -3], [1, -5], [5, 2], [-3, 4]]) q.rect(cx + a, hy + b, 2, 2, mud); return } q.ellipse(cx, hy, 7.5, 6, dusk); q.ellipse(cx, hy, 6.4, 5, rib); q.ellipse(cx + 0.2, hy, 3.8, 4, thorn); q.ellipse(cx + 0.2, hy, 2.4, 2.8, INK); q.rect(cx - 2, hy - 2, 2, 2, WHITE) })
    if (!back) { cross(1); wave(1) }
  }, spark(p, view, step) {
    // Cobweb, strung from elbow to rib.
    const c = hex('#b9b3a6'), d = sink(step), l = (a: number, b: number, x: number, y: number) => { for (let i = 0; i <= 12; i++) { const t = i / 12, u = Math.round(a + (x - a) * t), v = Math.round(b + (y - b) * t + Math.sin(t * Math.PI) * 1.4); if (!p.solid(u, v)) p.set(u, v, c) } }
    if (view === 'side') { l(45, 62 + d, 50, 76 + d); l(70, 60 + d, 66, 74 + d); return }
    const e = view === 'back' ? -1 : 1, x = (u: number) => 64 + e * u
    l(x(-31), 62 + d, x(-12), 54 + d); l(x(-31), 64 + d, x(-12), 61 + d); l(x(-31), 67 + d, x(-12), 72 + d); l(x(31), 59 + d, x(13), 52 + d); l(x(27), 64 + d, x(14), 72 + d)
  } },

  /** The Wanderer with a sword in each hand, bent into the cut: white hair in a high tail that streams away behind, a white jacket with wide sleeves edged in red, folded plates of gold over the chest, bronze to the elbows, a red sash, dark breeches and a round lamp of a plate on each knee. */
  wanderingRescuer: { w: 138, h: 98, body: 60, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 69, M = (u: number, y: number): Pt => [cx + e * u, y], s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], foot = 94
    const snow = hex('#f6f2f4'), lilac = hex('#cfc6dc'), gray = hex('#9a8fb0'), skin = hex('#f0c3a2'), shade = hex('#c98f76'), linen = hex('#f3ead9'), fold = hex('#cdbfae'), red = hex('#b8262f'), wine = hex('#7c1a2a'), gold = hex('#e8b54a'), glint = hex('#ffe39a'), brass = hex('#a8702c'), black = hex('#3a2c3a'), gleam = hex('#6a5364'), steel = hex('#f1ead8'), edge = hex('#b7a88f'), lamp = hex('#bfe6e0'), sea = hex('#5f9a9c')
    const sword = (at: Pt[], far = 1) => before(p, q => { const c = curve(at), [a, b] = c[0], [u, v] = c[3], l = Math.hypot(u - a, v - b) || 1, dx = (u - a) / l, dy = (v - b) / l; bar(q, [a - dx * 9, b - dy * 9], [a, b], 3, wine); q.ellipse(a - dx * 9, b - dy * 9, 1.8, 1.8, gold); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = 2 * (1 - t * 0.62); q.ellipse(x, y, r, r, lit(steel, far)); q.set(x - dy * 1.1, y + dx * 1.1, lit(edge, far)) }); bar(q, [a - dy * 4, b + dx * 4], [a + dy * 4, b - dx * 4], 2.6, gold) })
    const bracer = (from: Pt, to: Pt, k = 1) => before(p, q => { limb(q, [from, to], 6.6, lit(brass, k), 5.4); const n: Pt = [from[0] + (to[0] - from[0]) * 0.22, from[1] + (to[1] - from[1]) * 0.22], m: Pt = [from[0] + (to[0] - from[0]) * 0.8, from[1] + (to[1] - from[1]) * 0.8]; bar(q, [n[0], n[1] - 1], [m[0], m[1] - 1], 2.2, lit(gold, k)); q.ellipse(to[0], to[1], 3.4, 3.2, lit(hex('#7a4630'), k)) })
    const leg = (at: Pt[], k: number, o: number) => { before(p, q => { limb(q, [at[0], at[1]], 11, lit(black, k), 8.5); q.line(at[0][0] - 3, at[0][1] + 3, at[1][0] - 3, at[1][1] - 4, lit(gleam, k)); limb(q, [at[1], at[2]], 7.5, lit(gleam, k * 0.95), 6); const [x, y] = at[2]; q.poly([[x - 4, y - 2], [x + 3, y - 2], [x + 3 + (o > 0 ? 5 : 1), y + 4], [x - 4 - (o < 0 ? 5 : 0), y + 4]], lit(wine, k)) }); if (!back) before(p, q => { const [x, y] = at[1]; q.ellipse(x, y, 5, 5, brass); q.ellipse(x, y, 3.8, 3.8, sea); q.ellipse(x - 0.6, y - 0.6, 2.6, 2.6, lamp); q.set(x - 2, y - 2, WHITE) }) }
    const tail = (root: Pt, o: number) => { before(p, q => { for (const [dy, l, f] of [[3, 30, gray], [0, 37, lilac], [-4, 33, snow], [-1, 27, snow]] as [number, number, RGB][]) rope(q, [root, [root[0] + o * l * 0.35, root[1] - 4 + dy * 0.6], [root[0] + o * l * 0.72, root[1] - 3 + dy + w * 0.7], [root[0] + o * l, root[1] + 3 + dy * 1.6 - w]], 6, 1, f) }); before(p, q => { q.ellipse(root[0], root[1], 3.4, 3.4, red); q.rect(root[0] - 1, root[1] - 2, 2, 2, lit(red, 1.3)) }) }
    const ribbon = (at: Pt[], k = 1) => before(p, q => rope(q, at, 4.2, 1.4, t => lit(Math.sin(t * 9) > 0.1 ? red : wine, k)))
    const sleeve = (rim: Pt[], k = 1) => before(p, q => { const [, b, c, f] = rim; q.poly(rim, (x, y) => lit(Math.sin(x * 0.6 + y * 0.25) > 0.35 ? fold : linen, k)); bar(q, b, c, 2.8, red); bar(q, c, f, 2.8, red) })
    const hy = 24 + d
    // Folded plates, each lapped over the next like a fan.
    const fan = (x: number, y: number, n: number, o: number) => before(p, q => { for (let i = 0; i < n; i++) { const u = x + o * i * 4; q.poly([[u, y - i * 0.8], [u + o * 5, y - 1 - i * 0.8], [u + o * 6, y + 11 - i], [u + o * 1, y + 13 - i]], i % 2 ? gold : glint); q.line(u, y - i * 0.8, u + o * 1, y + 12 - i, brass) } })
    if (side) {
      const x = 62
      tail([x - 6, hy - 9], -1)
      sword([[x + 31, 36 + d + w * 0.4], [x + 42, 32 + d], [x + 55, 24 + d + w]], 0.88)
      before(p, q => limb(q, [[x + 4, 43 + d], [x + 15, 42 + d]], 7, lit(skin, 0.82))); bracer([x + 15, 42 + d], [x + 29, 37 + d + w * 0.4], 0.85)
      ribbon([[x - 6, 62 + d], [x - 17, 64 - w], [x - 24, 72 + w], [x - 35, 70 - w]], 0.85)
      leg([[x - 2, 64 + d], [x - 8 - s * 4, 76], [x - 19 - s * 8, foot - 4 - (s > 0 ? 2 : 0)]], 0.7, 1); leg([[x + 2, 64 + d], [x + 15 + s * 3, 73], [x + 12 + s * 9, foot - 4 - (s < 0 ? 3 : 0)]], 1, 1)
      before(p, q => { q.poly([[x - 7, 39 + d], [x + 9, 37 + d], [x + 11, 48 + d], [x + 6, 62 + d], [x - 7, 62 + d], [x - 9, 49 + d]], (u, v) => (v > 53 + d ? black : Math.sin(u * 0.7) > 0.4 ? fold : linen)); q.line(x - 7, 53 + d, x + 9, 53 + d, red, 2) })
      fan(x + 1, 41 + d, 3, 1)
      before(p, q => { q.poly([[x - 8, 59 + d], [x + 8, 59 + d], [x + 9, 64 + d], [x - 8, 64 + d]], red); q.line(x - 7, 60 + d, x + 7, 60 + d, lit(red, 1.3)) }); before(p, q => { q.poly([[x - 2, 63 + d], [x + 9, 63 + d], [x + 13, 72 + d], [x + 3, 75 + d]], gold); q.line(x + 4, 64 + d, x + 7, 73 + d, brass); q.line(x + 3, 75 + d, x + 12, 72 + d, red, 2) })
      ribbon([[x - 6, 62 + d], [x - 13, 69 + w], [x - 20, 79], [x - 30, 80 + w]])
      const hx = x + 4
      before(p, q => { q.rect(hx - 4, hy + 6, 6, 8, shade); q.ellipse(hx, hy, 8, 8.5, skin); q.poly([[hx + 4, hy - 2], [hx + 9.5, hy + 2], [hx + 8, hy + 4], [hx + 6, hy + 9], [hx - 1, hy + 8]], skin); q.rect(hx + 3, hy + 1, 4, 2, WHITE); q.rect(hx + 5, hy + 1, 2, 2, hex('#6c5a86')); q.line(hx + 2, hy - 1, hx + 7, hy, black); q.rect(hx + 5, hy + 6, 3, 1, hex('#a5483f')) })
      before(p, q => { q.poly([[hx - 9, hy - 3], [hx - 5, hy - 9], [hx + 2, hy - 11], [hx + 8, hy - 7], [hx + 10, hy], [hx + 6, hy - 2], [hx + 4, hy - 4], [hx + 2, hy + 2], [hx, hy + 9], [hx - 3, hy + 5], [hx - 6, hy + 10], [hx - 9, hy + 5]], (u, v) => (Math.sin(u * 0.9 - v * 0.3) > 0.55 ? lilac : snow)); q.line(hx - 7, hy - 4, hx - 2, hy + 6, gray) })
      sword([[x + 23, 59 + d - w * 0.4], [x + 37, 65 + d], [x + 51, 74 + d], [x + 61, 86 + d]])
      bracer([x + 6, 56 + d], [x + 21, 58 + d - w * 0.4]); sleeve([[x - 7, 40 + d], [x + 6, 41 + d], [x + 13, 57 + d], [x - 4, 64 + d], [x - 10, 52 + d]])
      before(p, q => q.poly([[x - 8, 38 + d], [x + 3, 37 + d], [x + 7, 44 + d], [x - 9, 46 + d]], round(x - 2, 41 + d, 9, 6, glint, gold, brass))); return
    }
    const spread = (k: number): Pt[] => [M(k * 5, 64 + d), M(k * (k < 0 ? 13 : 15), 76 + (k < 0 ? 0 : 1) - (k * s > 0 ? 2 : 0)), M(k * (k < 0 ? 20 : 17) + s * 1.5, foot - 4 - (k * s > 0 ? 4 : 0))]
    const upper = () => { sword([M(36, 33 + d + w * 0.4), M(47, 35 + d), M(61, 41 + d + w * 0.5)]); before(p, q => limb(q, [M(9, 43 + d), M(20, 39 + d)], 7.4, skin)); bracer(M(20, 39 + d), M(34, 33 + d + w * 0.4)) }
    const lower = () => { sword([M(25, 58 + d - w * 0.4), M(37, 62 + d), M(50, 71 + d), M(62, 86 + d)]); bracer(M(-4, 58 + d), M(22, 57 + d - w * 0.4)) }
    if (back) { lower(); upper() } else tail(M(5, hy - 9), 1)
    if (!back) ribbon([M(6, 62 + d), M(17, 65 + w), M(27, 62 - w), M(38, 70 + w)], 0.85)
    leg(spread(1), 0.8, e); leg(spread(-1), 1, -e)
    if (!back) upper()
    before(p, q => { q.poly([M(-9, 39 + d), M(10, 38 + d), M(12, 46 + d), M(9, 63 + d), M(-9, 63 + d), M(-12, 47 + d)], (u, v) => (v > 54 + d ? black : Math.sin(u * 0.7) > 0.4 ? fold : linen)); bar(q, M(-11, 54 + d), M(11, 54 + d), 2.4, red); if (back) { q.line(cx, 42 + d, cx, 52 + d, fold); q.poly([M(-7, 39 + d), M(7, 39 + d), M(0, 47 + d)], red) } })
    if (!back) { before(p, q => { q.poly([M(-8, 39 + d), M(1, 47 + d), M(9, 38 + d), M(4, 37 + d), M(-4, 37 + d)], skin); q.line(cx - 8, 39 + d, cx, 47 + d, red, 2); q.line(cx + 8, 38 + d, cx + 1, 47 + d, red, 2) }); fan(cx - 7, 46 + d, 4, 1) }
    before(p, q => { q.poly([M(-10, 60 + d), M(10, 60 + d), M(11, 65 + d), M(-11, 65 + d)], red); bar(q, M(-10, 61 + d), M(9, 61 + d), 1.2, lit(red, 1.3)) })
    before(p, q => { q.poly([M(1, 64 + d), M(12, 64 + d), M(18, 72 + d), M(6, 77 + d)], gold); for (const u of [4, 8]) q.line(...M(u, 65 + d), ...M(u + 4, 75 + d - u * 0.2), brass); bar(q, M(6, 77 + d), M(18, 72 + d), 2.4, red) })
    ribbon([M(-4, 63 + d), M(-7, 70 + w * 0.5), M(-3, 77), M(-8, 84 + w)]); ribbon([M(-3, 63 + d), M(-13, 67 + w), M(-22, 66), M(-31, 72 - w)])
    if (!back) lower()
    // The near sleeve, wide as a bell, under a bronze shoulder.
    sleeve(([[-5, 41], [-3, 58], [-22, 65], [-25, 58], [-13, 41]] as Pt[]).map(([u, v]) => M(u, v + d)))
    before(p, q => { q.ellipse(...M(-11, 42 + d), 8, 5.5, round(...M(-11, 42 + d), 8, 6, glint, gold, brass)); bar(q, M(-18, 45 + d), M(-5, 46 + d), 1.6, brass) }); before(p, q => q.poly([M(4, 37 + d), M(12, 38 + d), M(15, 45 + d), M(8, 46 + d)], linen))
    const hx = cx - e * 1
    before(p, q => {
      q.rect(hx - 3, hy + 6, 6, 9, shade); if (back) { q.ellipse(hx, hy, 9.5, 10, (u, v) => (Math.sin((u - hx) * 0.9 + v * 0.1) > 0.5 ? lilac : snow)); q.poly([[hx - 9, hy], [hx + 9, hy], [hx + 8, hy + 9], [hx + 4, hy + 7], [hx, hy + 11], [hx - 4, hy + 7], [hx - 8, hy + 10]], (u, v) => (Math.sin(u * 0.9 - v * 0.2) > 0.5 ? gray : lilac)); return }
      q.ellipse(hx, hy, 7.6, 8.4, skin); q.poly([[hx - 6, hy + 3], [hx + 6, hy + 3], [hx + 2, hy + 10], [hx - 2, hy + 10]], skin); q.poly([[hx + 5, hy - 2], [hx + 7, hy], [hx + 5, hy + 5], [hx + 2, hy + 9]], shade)
      for (const u of [-5, 2]) { q.rect(hx + u, hy + 1, 4, 2, WHITE); q.rect(hx + u + 1, hy + 1, 2, 2, hex('#6c5a86')) } q.line(hx - 6, hy - 1, hx - 2, hy, black); q.line(hx + 2, hy, hx + 5, hy - 1, black); q.rect(hx - 2, hy + 6, 3, 1, hex('#a5483f'))
    })
    if (back) { tail(M(4, hy - 7), -1); return }
    before(p, q => { const f: Fill = (u, v) => (Math.sin(u * 0.9 - v * 0.2) > 0.55 ? lilac : snow); q.poly([[hx - 9, hy + 9], [hx - 10, hy - 3], [hx - 6, hy - 10], [hx + 1, hy - 12], [hx + 7, hy - 9], [hx + 10, hy - 3], [hx + 9, hy + 8], [hx + 7, hy + 4], [hx + 6, hy - 2], [hx + 3, hy - 4], [hx + 1, hy + 1], [hx - 1, hy - 4], [hx - 4, hy], [hx - 6, hy - 1], [hx - 6, hy + 5]], f); q.line(hx - 3, hy - 10, hx - 6, hy - 3, gray); q.line(hx + 3, hy - 10, hx + 6, hy - 4, gray) })
  } },

  /** A scream with a fire for a body: a small face white-hot under a hood of crimson, branches like burning antlers reaching out from its shoulders, and a mantle of long arching plumes that fall all round it and end in curls of flame. */
  screamingNemesis: { w: 142, h: 110, body: 44, glow: 0.45, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 71, d = sink(step), a = step * 1.57
    const wine = hex('#5a1226'), blood = hex('#96182a'), red = hex('#d42a24'), flame = hex('#f4602a'), gold = hex('#ffa83c'), hot = hex('#ffe58c'), plum = hex('#341026')
    // What is farther off sinks into the dark red of the smoke.
    const tint = (c: RGB, k: number): RGB => mix(wine, c, Math.min(1, k * 1.5 - 0.5))
    const top: Pt = [side ? cx - 4 : cx, 30 + d]
    // A plume: a dark stem out of the hood, beads of light along it, and toward its end tongues of fire curling up off the back.
    const plume = (at: Pt[], n: number, k = 1, lick = 15) => before(p, q => {
      const way = at.map(([x, y], i): Pt => [x + Math.sin(a + n + i) * i * 0.8, Math.min(105, y + (i === 3 && y > 98 ? 5 : 0) + Math.cos(a + n * 1.7 + i) * i * 0.7)]), c = curve(way), o = Math.sign(at[at.length - 1][0] - at[0][0]) || 1
      // All the red first, then the orange, then the gold, so that the tongues run together into one fire.
      for (const [f, r, m] of [[red, 1, 8], [flame, 0.74, 6], [gold, 0.44, 3.6]] as [RGB, number, number][]) c.forEach(([x, y], i) => { const t = i / (c.length - 1); if (t > 0.4 && i % 4 === 0) { const l = lick * Math.sin(Math.min(1, (t - 0.34) * 1.7) * 2.5) * (i % 12 === 0 ? 1.15 : 0.5 + 0.25 * chance(i + n * 9 + step * 31)) * r, h = o * (0.2 + chance(i + n) * 0.5); rope(q, [[x, y], [x + h * l * 0.9, y - l * 0.45], [x + h * l * 0.9 - o * l * 0.05, y - l * 0.8], [x + h * l * 0.9 - o * l * 0.35, y - l]], m, 0.8, tint(f, k)) } })
      rope(q, way, 6.5, 4, t => tint(t < 0.3 ? blood : t < 0.6 ? red : flame, k)); rope(q, way.map(([x, y]): Pt => [x, y + 1]), 3, 2, t => tint(t < 0.35 ? wine : t < 0.6 ? blood : t < 0.8 ? gold : hot, k)); c.forEach(([x, y], i) => { if (i % 9 === 4) { q.rect(x - 1, y - 1, 2, 2, tint(i / c.length > 0.5 ? hot : gold, k)) } })
    })
    const antler = (x: number, y: number, o: number, k: number, sx = 1) => before(p, q => {
      const A = (u: number, v: number): Pt => [x + o * u * sx, y + v * 0.94 + Math.sin(a + u * 0.12) * u * 0.05], f = (t: number) => tint(t < 0.35 ? blood : t < 0.7 ? red : flame, k)
      rope(q, [A(0, 0), A(12, -5), A(24, -8), A(37, -14), A(53, -15)], 6, 1.2, f); rope(q, [A(10, -4), A(14, -14), A(11, -21), A(15, -27)], 4, 1, f); rope(q, [A(24, -8), A(29, -18), A(37, -23), A(43, -24)], 3.6, 1, f); rope(q, [A(28, -9), A(40, -6), A(50, -7), A(57, -3)], 3.4, 1, f); rope(q, [A(14, -5), A(25, 1), A(34, 1), A(41, 6)], 3.4, 1, f); rope(q, [A(13, -11), A(19, -19), A(24, -25)], 3, 1, f); rope(q, [A(38, -14), A(45, -19), A(51, -21)], 2.6, 1, f)
      for (const [u, v] of [[8, -4], [19, -7], [31, -11], [13, -15]]) { const [s, t] = A(u, v); q.rect(s, t, 2, 1, lit(gold, k)) }
    })
    const hx = top[0], hy = 31 + d
    const body = (o: number) => before(p, q => { const k = Math.sin(a) * 1.5; q.poly([[hx - 7, 40 + d], [hx + 7, 40 + d], [hx + 6 + o, 62 + d], [hx + 8 + o, 78 + d], [hx + 4 + o + k, 92], [hx + 1 + o, 82 + d], [hx - 1 + o - k, 95], [hx - 3 + o, 82 + d], [hx - 7 + o - k, 90], [hx - 8 + o, 76 + d], [hx - 6 + o, 60 + d]], (u, v) => { const t = Math.sin((u - hx) * 0.9 + Math.sin(v * 0.2 + a) * 0.8); return t > 0.6 ? flame : t > -0.3 ? red : blood }) })
    if (side) {
      antler(hx + 2, hy - 1, 1, 0.75, 0.7)
      plume([[hx - 2, 26 + d], [hx - 20, 40], [hx - 34, 62], [hx - 54, 72]], 1, 0.7); plume([[hx + 2, 26 + d], [hx + 13, 44], [hx + 21, 66], [hx + 38, 82]], 2, 0.7)
      body(-2)
      plume([[hx - 2, 25 + d], [hx - 23, 36], [hx - 40, 50], [hx - 58, 52]], 3); plume([[hx - 1, 26 + d], [hx - 17, 46], [hx - 28, 76], [hx - 46, 94]], 4); plume([[hx, 27 + d], [hx - 9, 52], [hx - 12, 82], [hx - 22, 101]], 5)
      plume([[hx + 1, 27 + d], [hx + 7, 54], [hx + 14, 82], [hx + 30, 101]], 6)
      antler(hx - 1, hy - 2, -1, 1, 0.9)
    } else {
      if (back) body(0)
      for (const o of [-1, 1]) { const k = o > 0 ? 0.9 : 1; if (!back) antler(hx + o * 4, hy - 3, o, k, 1.08)
        plume([[hx + o * 3, 25 + d], [hx + o * 22, 32], [hx + o * 38, 45], [hx + o * 56, 47]], 1 + o, 0.78 * k); plume([[hx + o * 3, 26 + d], [hx + o * 18, 40], [hx + o * 32, 62], [hx + o * 52, 72]], 2 + o, 0.9 * k) }
      if (!back) body(0)
      for (const o of [-1, 1]) { const k = o > 0 ? 0.92 : 1; plume([[hx + o * 2, 27 + d], [hx + o * 13, 46], [hx + o * 22, 74], [hx + o * 40, 92]], 4 + o * 2, k); plume([[hx + o * 1, 28 + d], [hx + o * 7, 52], [hx + o * 11, 80], [hx + o * 19, 101]], 7 + o, k); if (back) { plume([[hx, 30 + d], [hx + o * 2, 54], [hx + o * 2, 78], [hx + o * 6, 99]], 9 + o, k * 0.9); antler(hx + o * 4, hy - 3, o, k, 1.08) } }
    }
    // The hood, peaked, and the face in it with its mouth as far open as it goes.
    before(p, q => {
      const t = side ? 2 : 0; q.poly([[hx + t, hy - 17], [hx + 6 + t, hy - 9], [hx + 10 + t, hy + 2], [hx + 9, hy + 13], [hx + 4, hy + 18], [hx - 4, hy + 18], [hx - 9, hy + 13], [hx - 10, hy + 2], [hx - 6, hy - 9]], (u, v) => { const s = Math.sin((u - hx) * 1.1 + (v - hy) * 0.06 * Math.sign(u - hx)); return s > 0.5 ? flame : s > -0.4 ? red : blood })
      if (back) { q.line(hx, hy - 14, hx, hy + 14, gold); return }
      const x = side ? hx + 5 : hx, r = side ? 5 : 6.5
      q.ellipse(x, hy + 2, r + 0.8, 12, plum); q.ellipse(x, hy + 2, r, 11, gold); q.ellipse(x, hy + 1, r - 1.2, 9.5, hot)
      for (const u of side ? [1] : [-4, 2]) { q.poly([[x + u - 1, hy - 5], [x + u + 2, hy - 4], [x + u + 2, hy], [x + u, hy]], wine); q.set(x + u, hy - 3, WHITE) }
      q.ellipse(x + (side ? 2 : 0), hy + 7, side ? 2.6 : 3.4, 5.4, wine); q.ellipse(x + (side ? 2 : 0), hy + 8, side ? 1.4 : 2, 3.4, plum); q.rect(x - (side ? -1 : 2), hy + 3, side ? 2 : 4, 1, WHITE)
    })
  }, spark(p, _view, step) {
    for (let i = 0; i < 16; i++) { const x = 6 + ((i * 41 + step * 5) % 130), y = 6 + ((i * 29 + 92 - step * 7) % 92); if (!p.solid(x, y)) p.set(x, y, i % 3 ? hex('#ff8a3c') : hex('#ffd870')) }
  } },

  /** All arms and one mouth: a pale hairless thing whose head is thrown back to let out a cloud of pale green faces, every one of them crying, with a dark wet mane down its front, more long arms than it can keep count of, gray sickles at the elbows, and its phone in one hand, lit red. */
  fearOfMissingOut: { w: 138, h: 106, body: 46, glow: 0.08, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 69, M = (u: number, y: number): Pt => [cx + e * u, y], s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], W = (o: number) => (back ? Math.PI - o : o), ground = 101
    const skin = hex('#c9a394'), pale = hex('#ecd0bf'), lo = hex('#8f6a66'), nail = hex('#7f5a50'), sickle = hex('#8fa3a3'), gleam = hex('#cfdcd6'), slate = hex('#56686e'), gore = hex('#5b1c26'), mane = hex('#351820'), pit = hex('#200f18'), gum = hex('#a2433f'), tooth = hex('#f6ead2'), ghost = hex('#cfe6c4'), mist = hex('#f0f9e4'), murk = hex('#8fb391'), deep = hex('#45644f')
    const flesh = (k = 1): Fill => (u, v) => lit(Math.sin(u * 0.28 + v * 0.22) > 0.45 ? pale : Math.sin(u * 0.28 + v * 0.22) < -0.62 ? lo : skin, k)
    const knob = (q: Pixels, [x, y]: Pt, r: number, k: number) => q.ellipse(x, y, r, r, round(x, y, r, r, lit(mix(pale, WHITE, 0.3), k * 0.97), lit(pale, k * 0.96), lit(skin, k)))
    const arm = (at: Pt[], way: number, curl: number, k = 1, long = 15) => before(p, q => { const [x, y] = at[at.length - 1]; fingers(q, x, y, way, 0.42, 4, long, curl, lit(skin, k), lit(nail, k), 2.5); limb(q, at, 7, flesh(k), 4.6); knob(q, at[1], 4.2, k) })
    const hook = (x: number, y: number, o: number, k = 1, l = 19) => before(p, q => { rope(q, [[x, y], [x + o * 4, y + l * 0.4], [x + o * 3, y + l * 0.75], [x - o * 1, y + l]], 5.4, 1, t => lit(t < 0.3 ? slate : sickle, k)); rope(q, [[x - 1, y + 1], [x + o * 3 - 1, y + l * 0.4], [x + o * 2 - 1, y + l * 0.7]], 1.6, 1, lit(gleam, k)); q.ellipse(x, y, 4, 3.4, flesh(k)) })
    const leg = (at: Pt[], k: number) => before(p, q => { limb(q, at, 9, flesh(k), 5); const [x, y] = at[at.length - 1]; for (const u of [-4, 0, 4]) bar(q, [x, y], [x + u, y + 4], 2.4, lit(nail, k), 1.2); knob(q, at[1], 5, k) })
    // One of the faces: two hollows and a wail.
    const wail = (x: number, y: number, r: number, lean: number, n: number, k = 1) => before(p, q => { const o = ((step + n) % 4) * 0.35; q.ellipse(x, y, r, r * 1.18, round(x, y, r, r * 1.2, lit(mist, k), lit(ghost, k), lit(murk, k))); for (const u of [-0.42, 0.42]) q.ellipse(x + u * r + lean, y - r * 0.25, r * 0.24 + 0.4, r * 0.27 + 0.4, deep); q.line(x - r * 0.7 + lean, y - r * 0.62, x - r * 0.2 + lean, y - r * 0.8, murk); q.line(x + r * 0.2 + lean, y - r * 0.8, x + r * 0.7 + lean, y - r * 0.62, murk); q.ellipse(x + lean * 1.3, y + r * 0.52, r * 0.3 + 0.4, r * 0.34 + o, deep) })
    const phone = (x: number, y: number) => before(p, q => { q.rect(x - 4, y - 6, 8, 12, INK); q.rect(x - 3, y - 5, 6, 9, back ? hex('#3b3542') : hex('#ff5148')); if (!back) { q.rect(x - 2, y - 4, 4, 2, hex('#ffd0c0')); q.rect(x - 2, y, 2, 2, WHITE) } })
    const cloud = (x: number, y: number, o: number, k = 1) => {
      before(p, q => { rope(q, [[x, y], [x + o * 12, y + 1], [x + o * 24, y - 3 + w * 0.5]], 7, 26, lit(ghost, k)); rope(q, [[x, y - 1], [x + o * 13, y - 3], [x + o * 24, y - 10]], 2, 2, lit(mist, k)); rope(q, [[x + o * 4, y + 3], [x + o * 16, y + 9], [x + o * 26, y + 20 + w], [x + o * 32, y + 33]], 8, 2, lit(ghost, k)) })
      wail(x + o * 22, y + 15 + w * 0.5, 7.5, o * 1.2, 1, k * 0.94); wail(x + o * 24, y - 12 - w * 0.5, 8, o, 2, k); wail(x + o * 38, y + 3 + w, 8.5, o * 1.4, 3, k)
    }
    const fringe = (pts: Pt[]) => before(p, q => q.poly(pts, (u, v) => { const t = Math.sin(u * 1.1 + Math.sin(v * 0.13) * 1.6); return t > 0.55 ? gore : t > -0.5 ? mane : pit }))
    if (side) {
      const x = 52
      arm([[x + 2, 50 + d], [x + 17, 58 + d], [x + 31, 52 + d + w]], 0, 0.5, 0.66); arm([[x - 4, 48 + d], [x - 17, 38 + d], [x - 27, 26 + d - w]], -2.2, 0.4, 0.66)
      hook(x + 9, 62 + d, 1, 0.7)
      leg([[x + 2, 77 + d], [x + 20 - s * 4, 78], [x + 16 - s * 9, ground - 4 - (s < 0 ? 4 : 0)]], 0.64); leg([[x - 6, 77 + d], [x - 23 + s * 3, 80], [x - 20 + s * 7, ground - 4 - (s > 0 ? 3 : 0)]], 0.64)
      before(p, q => { q.poly([[x - 9, 36 + d], [x + 5, 38 + d], [x + 8, 54 + d], [x + 7, 78 + d], [x - 2, 84 + d], [x - 12, 78 + d], [x - 11, 62 + d], [x - 14, 48 + d]], flesh(0.95)); for (let i = 0; i < 7; i++) q.rect(x - 13 + Math.abs(i - 3) * 0.7, 43 + i * 5 + d, 3, 2, pale) })
      fringe([[x - 2, 34 + d], [x + 11, 38 + d], [x + 13, 56 + d], [x + 10, 72 + d + w], [x + 7, 64 + d], [x + 5, 79 + d - w], [x + 1, 66 + d], [x - 2, 54 + d]])
      cloud(x + 14, 30 + d, 1)
      const hx = x, hy = 26 + d
      before(p, q => { q.poly([[hx - 9, hy + 6], [hx + 4, hy + 8], [hx + 17, hy + 4], [hx + 19, hy + 8], [hx + 13, hy + 15], [hx + 2, hy + 18], [hx - 9, hy + 15]], flesh()); for (let i = 0; i < 4; i++) bar(q, [hx + 6 + i * 3.4, hy + 8 - i * 0.8], [hx + 7 + i * 3.4, hy + 3 - i * 0.8], 2.4, tooth, 1) })
      before(p, q => { q.poly([[hx - 7, hy + 9], [hx - 1, hy + 2], [hx + 7, hy + 2], [hx + 8, hy + 7]], gum) })
      before(p, q => { q.poly([[hx - 11, hy + 10], [hx - 15, hy], [hx - 13, hy - 10], [hx - 4, hy - 17], [hx + 8, hy - 19], [hx + 18, hy - 15], [hx + 21, hy - 8], [hx + 17, hy - 5], [hx + 7, hy - 4], [hx, hy + 1], [hx - 2, hy + 9]], round(hx, hy - 6, 19, 15, pale, skin, lo)); q.line(hx + 2, hy - 1, hx + 18, hy - 6, gum, 2); for (const [a, b] of [[-6, -9], [-2, -12], [5, -14]]) q.line(hx + a, hy + b, hx + a + 4, hy + b - 1, lo); for (let i = 0; i < 5; i++) bar(q, [hx + 4 + i * 3.4, hy - 2 - i * 0.9], [hx + 4 + i * 3.4, hy + 3 - i * 0.9], 2.4, tooth, 1) })
      leg([[x - 1, 79 + d], [x + 13 + s * 4, 84], [x + 7 + s * 10, ground - 4 - (s > 0 ? 4 : 0)]], 1); leg([[x - 8, 78 + d], [x - 24 - s * 3, 76], [x - 31 - s * 6, ground - 4 - (s < 0 ? 4 : 0)]], 0.92)
      arm([[x - 7, 46 + d], [x - 23, 52 + d], [x - 35, 44 + d + w]], -2.9, 0.4); hook(x - 8, 58 + d, -1); hook(x + 4, 50 + d, 1)
      arm([[x - 4, 63 + d], [x + 11, 75 + d], [x + 27, 69 + d - w * 0.6]], -0.3, 0.5, 1, 9); phone(x + 32, 65 + d - w * 0.6); return
    }
    const hx = cx, hy = 27 + d
    const rest = (k: number) => { arm([M(12, 47 + d), M(33, 41 + d), M(47, 26 + d + w)], W(-0.75), back ? -0.5 : 0.5, k); arm([M(-11, 50 + d), M(-30, 55 + d), M(-44, 60 + d - w * 0.5)], W(Math.PI - 0.2), back ? 0.4 : -0.4, k * 0.9) }
    const near = () => { arm([M(12, 55 + d), M(33, 58 + d), M(46, 68 + d - w * 0.6)], W(0.5), back ? -0.4 : 0.4, back ? 0.72 : 1); arm([M(-10, 66 + d), M(-27, 76 + d), M(-41, 71 + d + w * 0.5)], W(Math.PI + 0.3), back ? -0.3 : 0.3, back ? 0.72 : 1, 9); phone(...M(-46, 68 + d + w * 0.5)) }
    if (back) { cloud(...M(-9, hy + 4), 1, 0.9); near() } else rest(0.82)
    hook(...M(15, 40 + d), e, 0.8); leg([M(9, 78 + d), M(30, 78), M(35, ground - 4 - (s < 0 ? 3 : 0))], 0.62)
    leg([M(8, 78 + d), M(35 - s * 2, 72), M(46 + s * 2, ground - 4 - (s > 0 ? 5 : 0))], 0.94); leg([M(-8, 78 + d), M(-24 + s * 2, 80), M(-33 + s * 2, ground - 4 - (s < 0 ? 5 : 0))], 1)
    before(p, q => { q.poly([M(-10, 38 + d), M(10, 38 + d), M(15, 48 + d), M(11, 60 + d), M(14, 74 + d), M(8, 84 + d), M(-8, 84 + d), M(-14, 74 + d), M(-11, 60 + d), M(-15, 48 + d)], flesh(0.96)); if (back) { for (let i = 0; i < 9; i++) q.rect(cx - 2, 40 + i * 5 + d, 4, 3, pale); for (let i = 0; i < 4; i++) for (const o of [-1, 1]) q.line(cx + o * 4, 46 + i * 6 + d, cx + o * 9, 49 + i * 6 + d, lo) } })
    if (!back) fringe([M(-9, 38 + d), M(9, 38 + d), M(11, 52 + d), M(8, 66 + d), M(10, 76 + d + w * 0.5), M(5, 72 + d), M(3, 83 + d - w * 0.5), M(-1, 74 + d), M(-4, 82 + d + w * 0.5), M(-6, 70 + d), M(-10, 75 + d), M(-10, 54 + d)])
    before(p, q => {
      q.poly([[hx - 15, hy + 1], [hx - 14, hy - 11], [hx - 7, hy - 19], [hx + 3, hy - 21], [hx + 12, hy - 16], [hx + 17, hy - 6], [hx + 15, hy + 7], [hx + 9, hy + 16], [hx, hy + 19], [hx - 9, hy + 16], [hx - 14, hy + 9]], round(hx, hy - 2, 18, 20, pale, skin, lo))
      if (back) { for (const [a, b] of [[-8, -8], [2, -12], [6, -3], [-3, 2]]) q.line(hx + a, hy + b, hx + a + 4, hy + b + 1, lo); return }
      for (const [a, b] of [[-6, -14], [1, -16], [6, -13]]) q.line(hx + a, hy + b, hx + a + 4, hy + b + 1, lo)
      q.ellipse(hx - 0.5, hy + 2, 12.5, 12.5, gum); q.ellipse(hx - 0.5, hy + 2, 10.5, 10.5, pit)
      for (let i = 0; i < 16; i++) { const t = (i / 16) * 6.283, c = Math.cos(t), n = Math.sin(t), l = 6.6 - (i % 2) * 1.2 - (step % 2) * 0.6; bar(q, [hx - 0.5 + c * 11.5, hy + 2 + n * 11.5], [hx - 0.5 + c * l, hy + 2 + n * l], 3, tooth, 0.8) }
    })
    if (back) { rest(1); hook(...M(-14, 62 + d), -e); hook(...M(13, 64 + d), e, 0.9); return }
    cloud(hx - 4, hy + 4, -1)
    hook(...M(13, 66 + d), 1); hook(...M(-15, 55 + d), -1)
    near()
  } },
} satisfies Record<string, Beast>
