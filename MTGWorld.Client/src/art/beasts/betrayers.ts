import { type Fill, hex, lit, Pixels } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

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
/** Part of the way from one point to another. */
const along = (a: Pt, b: Pt, k: number): Pt => [a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k]

const DUST = ['#15100e', '#2b201a', '#45352a', '#614c39', '#80694c', '#a28a64', '#c4ad82'].map(hex)
/** Heaps of dust that stream away from a dark middle, and roll as the steps go by. */
const dust = (p: Pixels, heaps: [number, number, number, number][], [fx, fy]: Pt, step: number, dark = 0) => heaps.forEach(([x, y, rx, ry], i) => {
  const w = Math.sin(i * 2.1 + step * Math.PI / 2)
  p.ellipse(x + w * 0.8, y, rx + 1 + w * 0.7, ry + 1 - w * 0.6, (a, b) => {
    // The edge is all tufts, blown one way.
    const k = Math.hypot((a + 0.5 - x) / rx, (b + 0.5 - y) / ry), t = Math.atan2(b - y, a - x), tuft = (t * 11 + k * 5 + i + step * Math.PI / 2) / (Math.PI * 2); if (b < 60 && k > 0.84 + 0.17 * (tuft - Math.floor(tuft))) return null
    const u = a - fx, v = b - fy, r = Math.hypot(u, v * 1.15), curl = Math.sin(Math.atan2(v, u) * 9 + r * 0.24 + Math.sin(r * 0.5) * 0.8 - step * Math.PI / 2)
    return DUST[Math.max(0, Math.min(6, Math.floor(r / 9 + curl * 0.9 - dark - (b - y) / ry * 0.55 + 0.4)))]
  })
})
/** One of the eyes that float about a spirit: a pearl in a shell of gold. From behind there is only the shell. */
const pearl = (p: Pixels, x: number, y: number, r: number, back: boolean) => before(p, q => {
  q.ellipse(x, y, r + 1.6, r + 1.6, ball(GOLD, x, y, r + 1.6, r + 1.6)); if (back) { q.ellipse(x, y, r * 0.5, r * 0.5, hex('#9c7420')); return }
  q.ellipse(x + 0.6, y + 0.4, r, r, hex('#2a2336')); q.ellipse(x + 0.6, y + 0.6, r * 0.68, r * 0.68, hex('#8d86ab')); q.rect(x - 0.4, y - 0.6, r > 3 ? 2 : 1, r > 3 ? 2 : 1, WHITE)
})
/** A hut with a roof of straw in three tiers, tipped over by so much. */
const hut = (p: Pixels, x: number, y: number, tip: number, k: number) => {
  const at = (u: number, v: number): Pt => [x + (u * Math.cos(tip) - v * Math.sin(tip)) * k, y + (u * Math.sin(tip) + v * Math.cos(tip)) * k], straw = hex('#f0c63a')
  p.poly([at(-8, -1), at(8, -1), at(8, 6), at(-8, 6)], hex('#7a3f28')); p.poly([at(-3, 0), at(1, 0), at(1, 6), at(-3, 6)], hex('#35201c')); p.poly([at(4, 1), at(6, 1), at(6, 3), at(4, 3)], hex('#35201c'))
  const tier = (v: number, a: number, b: number, h: number, t: number) => { p.poly([at(-a, v), at(a, v), at(b, v + h), at(-b, v + h)], (u, w) => lit(straw, (u * 2 + w + 200) % 5 < 1 ? t * 0.84 : t)); p.poly([at(-b, v + h - 1.2), at(b, v + h - 1.2), at(b, v + h), at(-b, v + h)], hex('#a8742a')) }
  tier(-6, 9, 13, 6, 0.95); tier(-11, 6, 10, 6, 1.05); tier(-16, 2, 7, 6, 1.15); p.line(...at(-3, -16), ...at(3, -16), hex('#fbe89a'), 1)
}
const tooth = (p: Pixels, x: number, y: number, w: number, h: number, lean = 0) => { p.poly([[x - w / 2, y], [x + w / 2, y], [x + lean, y + h]], hex('#ecc79a')); p.line(x - w / 2 + 0.5, y, x + lean * 0.7 - 0.5, y + h * 0.6, hex('#fff0d0')) }

/** Betrayers of Kamigawa. */
export const BETRAYERS = {
  /** A landslide of brown dust with a grudge: crooked teeth and two yellow slits in its black middle, pearls in gold shells floating about it for eyes, and somebody's straw hut borne off on its shoulder. */
  hokori: { w: 86, h: 68, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 43, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, bob = (i: number) => Math.round(Math.sin(i * 1.9 + step * Math.PI / 2) * 1.6)
    const slit = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, along(a, b, 0.5), 1, hex('#ffe23c'), 3.4); bar(q, along(a, b, 0.5), b, 3.4, hex('#ffe23c'), 1); q.line(...along(a, b, 0.35), ...along(a, b, 0.6), hex('#fffbc0')) }
    const straws = (q: Pixels, list: [number, number, number][]) => list.forEach(([x, y, l], i) => q.line(x + bob(i), y + bob(i + 2), x + bob(i) + l, y + bob(i + 2) - 2, hex('#f0c63a')))
    if (side) {
      const f: Pt = [60, 38 + d]
      dust(p, [[14, 61, 11, 5], [24, 55, 15, 10], [66, 60, 14, 6], [44, 58, 28, 8], [34, 42, 19, 18], [46, 27, 19, 18], [58, 22, 15, 12]], f, step)
      // The jaws, one heap over another with the dark between.
      p.poly([[50, 30], [77, 27], [75, 50], [54, 53], [46, 42]], DUST[0])
      dust(p, [[50, 23, 13, 11], [61, 20, 16, 11], [72, 24 - s, 8, 7]], [62, 40], step); dust(p, [[52, 57, 12, 7], [65, 56 + d, 13, 6]], [60, 36], step)
      for (const [x, h] of [[56, 6], [61, 8], [66, 6], [71, 8], [75, 5]]) tooth(p, x, 31 - (x > 68 ? s : 0), 4.4, h, -1); for (const [x, h] of [[59, -6], [65, -8], [71, -6]]) tooth(p, x, 51 + d, 4.4, h, 1)
      slit(p, [60, 20 + d], [69, 24 + d]); before(p, q => hut(q, 27, 41 + d, -0.3 + s * 0.07, 0.95)); dust(p, [[22, 51, 11, 5], [33, 50, 8, 5]], f, step)
      pearl(p, 47, 15 + bob(0), 4.4, false); pearl(p, 66, 10 + bob(1), 3.6, false); pearl(p, 8, 35 + bob(2), 2.6, false); straws(p, [[40, 40, 3], [47, 46, 3]]); return
    }
    const f: Pt = [X(4), 36 + d], heaps: [number, number, number, number][] = [[X(-31), 60, 9, 6], [X(30), 60, 10, 6], [cx, 58, 33, 9], [X(-22), 47, 15, 13], [X(24), 46, 14, 14], [X(-12), 31, 18, 16], [X(15), 26, 20, 19], [X(8), 17, 19, 12], [cx, 42, 24, 18]]
    if (back) {
      before(p, q => hut(q, X(-25), 34 + d, 0.3 - s * 0.07, 0.95)); dust(p, heaps, [X(-4), 66], step, 1.4); dust(p, [[X(-26), 49, 12, 10], [X(14), 52, 15, 10], [X(-6), 54, 13, 9]], [X(-4), 74], step, 1)
      pearl(p, X(-13), 14 + bob(0), 4.4, true); pearl(p, X(16), 11 + bob(1), 4.4, true); pearl(p, X(-37), 26 + bob(2), 2.8, true); pearl(p, X(37), 25 + bob(3), 2.6, true); return
    }
    dust(p, heaps, f, step, 0.5)
    const gape = [0, 2, 1, 2][step % 4], y = 33 + d
    p.poly([[cx - 14, y - 1], [cx - 4, y], [cx + 20, y + 7], [cx + 19, y + 15 + gape], [cx + 9, y + 19 + gape], [cx - 6, y + 16 + gape], [cx - 14, y + 8]], DUST[0])
    for (const [u, h] of [[-11, 5], [-5, 7], [0, 6], [5, 9], [10, 6], [15, 7]]) tooth(p, cx + u, y + 1 + Math.max(0, u + 4) * 0.28, 4.4, h, 0.6)
    for (const [u, h] of [[-8, -6], [-2, -9], [4, -7], [10, -8], [15, -5]]) tooth(p, cx + u, y + 14 + gape + (u < 0 ? u * 0.4 : Math.min(4, u) * 0.5), 4.4, h, -0.6)
    slit(p, [cx - 8, y - 15], [cx - 2, y - 5]); slit(p, [cx + 21, y - 8], [cx + 10, y - 2])
    before(p, q => hut(q, cx - 23, 47 + d, -0.3 + s * 0.07, 1)); dust(p, [[cx - 32, 58, 8, 5], [cx - 20, 57, 11, 5]], f, step); straws(p, [[cx - 11, 46, 3], [cx - 5, 53, 3], [cx - 10, 39, 2]])
    pearl(p, cx - 13, 14 + bob(0), 4.4, false); pearl(p, cx + 16, 11 + bob(1), 4.4, false); pearl(p, cx - 37, 26 + bob(2), 2.8, false); pearl(p, cx + 37, 25 + bob(3), 2.6, false)
  } },

  /** A man folded up small on his toes, all in gray cloth but for one careful look: blue scales hemmed with gold, bare arms, a dagger held up behind him, and a stolen scroll as big as himself tied across his back. */
  ninjaOfTheDeepHours: { w: 64, h: 52, body: 36, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 28 : back ? 34 : 30, foot = 50, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const gray = hex('#8b909a'), dim = hex('#5b606c'), pale = hex('#b9bec6'), pants = hex('#6f757d'), blue = hex('#3d4fa0'), navy = hex('#26306c'), skin = hex('#d99a68'), dark = hex('#9a5f3c'), paper = hex('#efe2b4'), fold = hex('#bda873'), rope = hex('#b07a34'), shoe = hex('#2c2c38')
    const scales: Fill = (x, y) => ((x + (Math.floor(y / 2) % 2) * 2 + 80) % 4 < 1 ? navy : blue)
    const leg = (q: Pixels, hip: Pt, knee: Pt, toe: Pt, t: number, dir: number) => {
      limb(q, [hip, knee], 9, lit(pants, t), 8); limb(q, [knee, [toe[0], toe[1] - 4]], 7.5, lit(pants, t * 0.9), 5); const m = along(hip, knee, 0.45); bar(q, [m[0], m[1] - 4], [m[0] + dir, m[1] + 4], 2, rope)
      q.line(knee[0] - 2, knee[1] - 2, knee[0] + 1, knee[1] - 3, lit(gray, t * 1.1)); q.rect(toe[0] - (side ? 2 : 2.5), toe[1] - 3, side ? 7 : 5, 3, shoe)
    }
    const arm = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 6, lit(skin, t), 4.4); q.rect(at[0][0] - 1, at[0][1] - 2, 2, 2, lit(skin, t * 1.2)); bar(q, along(at[1], at[2], 0.25), along(at[1], at[2], 0.85), 5.6, lit(gray, t), 5); q.ellipse(at[2][0], at[2][1], 2.6, 2.4, lit(skin, t)) }
    const dagger = (q: Pixels, [x, y]: Pt, dir: number) => { q.rect(x - 1, y - 1, 3, 4, hex('#6b3a26')); q.rect(x - 2, y - 2, 5, 1, GOLD); q.poly([[x - 1, y - 2], [x + 2, y - 2], [x + 2.5, y - 6], [x + dir * 2.5 + 0.5, y - 12], [x - 2 + (dir > 0 ? 1 : 0), y - 7]], (u, v) => (u > x + 0.5 || v < y - 9 ? WHITE : STEEL)) }
    // The roll: pale along its upper edge, tied in two places, and wound up like a snail at the end one sees.
    const scroll = (q: Pixels, a: Pt, b: Pt, end: boolean) => {
      bar(q, a, b, 11, paper); const n = Math.hypot(b[0] - a[0], b[1] - a[1]), ux = (b[1] - a[1]) / n, uy = -(b[0] - a[0]) / n, g = ux * uy > 0 || ux > 0 ? 1 : -1
      bar(q, [a[0] + ux * 3.6 * g, a[1] + uy * 3.6 * g], [b[0] + ux * 3.6 * g, b[1] + uy * 3.6 * g], 3.4, fold); q.line(a[0] - ux * 2, a[1] - uy * 2, b[0] - ux * 2, b[1] - uy * 2, hex('#fff8dc'))
      q.ellipse(a[0], a[1], 5.4, 4.6, fold); for (const k of [0.28, 0.36]) { const m = along(a, b, k); bar(q, [m[0] - ux * 6, m[1] - uy * 6], [m[0] + ux * 6, m[1] + uy * 6], 2, rope) }
      q.ellipse(b[0], b[1], 5.8, 5.2, paper); if (end) { q.ellipse(b[0], b[1], 4.6, 4, fold); q.ellipse(b[0], b[1], 3.6, 3, paper); q.ellipse(b[0] + 0.5, b[1] + 0.3, 2.3, 1.8, fold); q.rect(b[0] - 0.5, b[1] - 0.5, 2, 1, hex('#7d6438')) }
    }
    const tails = (q: Pixels, x: number, y: number, dir: number, long: number) => { for (const [i, v] of [[0, 1], [1, 9]]) { const w = Math.sin(step * Math.PI / 2 + i) * 1.6, l = long - i * 4; q.poly([[x, y - 1], [x + dir * l * 0.5, y + v * 0.4 - 1.5 + w], [x + dir * l, y + v - 1 - w], [x + dir * l * 0.5, y + v * 0.6 + 2 + w], [x, y + 3]], i ? pale : gray) } }
    if (side) {
      const top = 23 + d, hip: Pt = [cx - 6, 36 + d], hx = cx + 10, hy = top - 6
      before(p, q => { const h: Pt = [cx + 21 + s, top - 5]; arm(q, [[cx + 4, top + 3], [cx + 15, top + 3], h], 0.82); dagger(q, h, 1) })
      before(p, q => leg(q, hip, [cx + 5 - s * 2, 35 + d], [cx + 2 - s * 5, foot - (s < 0 ? 1 : 0)], 0.75, 0))
      before(p, q => { q.poly([[cx - 2, top], [cx + 6, top - 1], [cx + 9, top + 5], [cx + 2, hip[1] + 2], [cx - 11, hip[1] + 2], [cx - 9, hip[1] - 6]], scales); q.poly([[cx - 11, hip[1]], [cx - 4, hip[1]], [cx - 9, hip[1] + 8], [cx - 16 - d, hip[1] + 7]], scales); q.line(cx - 15 - d, hip[1] + 7, cx - 10, hip[1] + 8, GOLD); q.line(cx + 8, top + 5, cx + 3, hip[1], GOLD); bar(q, [cx - 9, hip[1] - 1], [cx + 3, hip[1]], 2.4, rope) })
      before(p, q => scroll(q, [cx - 17, 33 + d], [cx - 1, 9 + d], true)); p.line(cx - 7, 18 + d, cx + 5, top + 6, rope, 2)
      before(p, q => leg(q, [hip[0] + 1, hip[1] + 1], [cx + 5 + s * 2, 37 + d], [cx - 2 + s * 5, foot - (s > 0 ? 1 : 0)], 1, 0))
      before(p, q => tails(q, hx - 6, hy, -1, 17))
      before(p, q => {
        orb(q, hx, hy, 8, 7.6, gray); q.poly([[hx - 1, hy - 1], [hx + 8, hy - 2], [hx + 9, hy + 1], [hx, hy + 2]], skin); q.rect(hx + 5, hy - 1, 2, 2, INK); q.rect(hx + 4, hy - 2, 5, 1, dark)
        q.poly([[hx - 4, hy + 2], [hx + 9, hy + 1], [hx + 11, hy + 4], [hx + 8 - d, hy + 13], [hx + 4, hy + 10], [hx - 2, hy + 9]], (x, y) => (y < hy + 2 && x > hx || Math.abs(x - hx - 4 - (y - hy) * 0.2) < 1.1 ? pale : x < hx - 1 ? dim : gray)); q.line(hx - 6, hy - 2, hx + 3, hy - 6, pale)
      })
      before(p, q => arm(q, [[cx + 2, top + 4], [cx + 9 - s, top + 13], [cx + 12 - s * 4, foot - 3 - (s > 0 ? 2 : 0)]], 1)); return
    }
    const top = 24 + d, hy = top - 7, hx = X(2)
    const knife = (q: Pixels) => { const h: Pt = [X(22), 15 + d - s]; arm(q, [[X(8), top + 4], [X(18), top + 3], h], back ? 1 : 0.88); dagger(q, h, -e) }, plant = (q: Pixels) => arm(q, [[X(-8), top + 4], [X(-10), top + 13], [X(-4), foot - 3 - (s > 0 ? 3 : 0)]], back ? 0.85 : 1)
    const squat = (q: Pixels) => { leg(q, [cx - 3, 37 + d], [cx - 14, 35 + d], [cx - 11, foot - (s > 0 ? 3 : 0)], back ? 0.9 : 1, -1); leg(q, [cx + 3, 37 + d], [cx + 14, 35 + d], [cx + 11, foot - (s < 0 ? 3 : 0)], back ? 1 : 0.86, 1) }
    const coat = (q: Pixels) => { q.poly([[cx - 9, top + 1], [cx + 9, top + 1], [cx + 7, 38 + d], [cx - 7, 38 + d]], scales); q.poly([[cx - 6, 37 + d], [cx + 6, 37 + d], [cx + 8 + s, 46 + d], [cx - 8 + s, 46 + d]], scales); q.rect(cx - 8 + s, 46 + d, 16, 1, GOLD); q.rect(cx - 7, 36 + d, 14, 2, rope) }
    if (back) {
      before(p, plant); before(p, knife); before(p, squat); before(p, coat); before(p, q => orb(q, hx, hy, 8, 7.6, gray)); before(p, q => scroll(q, [X(-15), 34 + d], [X(-5), 9 + d], false))
      before(p, q => { q.line(hx - 6, hy - 3, hx + 4, hy - 4, pale); q.rect(hx - 1, hy, 4, 3, pale); tails(q, hx + 1, hy + 2, -1, 15) }); p.line(X(-9), 24 + d, X(7), 33 + d, rope, 2); return
    }
    before(p, q => scroll(q, [X(-17), 32 + d], [X(-8), 8 + d], true)); before(p, knife); before(p, squat); before(p, coat); p.line(cx - 8, top + 2, cx + 6, 36 + d, rope, 2); p.line(cx + 6, top + 2, cx, top + 8, GOLD)
    before(p, q => tails(q, hx + 5, hy, 1, 14))
    before(p, q => {
      orb(q, hx, hy, 8, 7.6, gray); q.line(hx - 6, hy - 3, hx + 5, hy - 6, pale); q.rect(hx - 6, hy - 1, 12, 3, skin); q.rect(hx - 6, hy - 2, 12, 1, dark); q.rect(hx - 2, hy - 1, 4, 1, dark)
      for (const x of [hx - 5, hx + 2]) { q.rect(x, hy, 3, 1, WHITE); q.rect(x + 1, hy, 2, 2, INK) }
      q.poly([[hx - 8, hy + 2], [hx + 8, hy + 2], [hx + 10, hy + 7], [hx + 13 + s, hy + 12], [hx + 6, hy + 11], [hx + 3 + s, hy + 15], [hx - 2, hy + 10], [hx - 7, hy + 7]], (x, y) => (y < hy + 3 ? pale : x > hx + 4 + (y - hy) * 0.4 ? dim : Math.abs(x - hx + 1 - (y - hy) * 0.5) < 1.1 ? pale : gray))
    })
    before(p, plant)
  } },

  /** A white rat on her toes with her hair blown back: a dark hood down over the snout, eyes that smoke red, prayer slips pinned to her chest, a sickle longer than herself in one hand and a hook on a chain in the other. */
  inkEyes: { w: 88, h: 72, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 40 : 44, foot = 70, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const fur = hex('#dfe0e4'), shade = hex('#9a9eac'), hood = hex('#4a3638'), deep = hex('#2b2024'), hide = hex('#6a4a3c'), pink = hex('#c99a7c'), slip = hex('#f0a83c'), tan = hex('#b98a50'), iron = hex('#5d6474')
    const leg = (q: Pixels, hip: Pt, knee: Pt, hock: Pt, toe: Pt, t: number) => {
      limb(q, [hip, knee], 10, lit(fur, t), 8); limb(q, [knee, hock], 7, lit(fur, t), 4.6); for (const [u, v] of [[-3, 3], [0, 5], [3, 2]]) q.line(knee[0] + u, knee[1] + v - 3, knee[0] + u, knee[1] + v, lit(shade, t)); bar(q, hock, [toe[0], toe[1] - 2], 5, lit(hide, t)); bar(q, along(knee, hock, 0.75), hock, 5.6, lit(hood, t)); q.rect(knee[0] - 4, knee[1] - 4, 8, 2, lit(hood, t))
      for (const u of side ? [-2, 1, 4] : [-4, -1, 2]) { q.rect(toe[0] + u, toe[1] - 3, 3, 2, lit(pink, t)); q.rect(toe[0] + u + (side ? 1 : 0), toe[1] - 1, 2, 1, lit(shade, t)) }
    }
    const arm = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 7, lit(fur, t), 5); const a = along(at[1], at[2], 0.25), b = along(at[1], at[2], 0.85); bar(q, a, b, 6.4, lit(hide, t), 6); q.line(...along(a, b, 0.5), at[1][0], at[1][1] + 4, lit(deep, t)); q.ellipse(at[2][0], at[2][1], 3, 2.8, lit(pink, t)) }
    // The great blade: out of the top of its shaft, broad, and curved back over her like a new moon.
    const sickle = (q: Pixels, [x, y]: Pt, dir: number) => {
      bar(q, [x + dir * 4, y + 11], [x - dir, y - 9], 3, hide); q.rect(x - 2 - dir, y - 11, 5, 3, iron); bar(q, [x + dir * 2, y + 5], [x + dir * 3, y + 8], 3, tan)
      const r: Pt[] = [[x - dir * 3, y - 9], [x + dir * 2, y - 9], [x + dir * 4, y - 17], [x + dir * 2, y - 26], [x - dir * 5, y - 33], [x - dir * 17, y - 36], [x - dir * 9, y - 29], [x - dir * 5, y - 22], [x - dir * 4, y - 15]]
      q.poly(r, STEEL); q.poly([r[2], r[3], r[4], r[5], [x - dir * 5, y - 30], [x, y - 24], [x + dir * 1.6, y - 16]], hex('#a3adbd')); q.line(...r[5], ...r[6], WHITE); q.line(...r[6], ...r[7], WHITE); q.line(...r[7], ...r[8], WHITE)
    }
    const chain = (q: Pixels, a: Pt, b: Pt, sag: number, dir: number) => {
      const n = Math.round(Math.hypot(b[0] - a[0], b[1] - a[1])); for (let i = 0; i <= n; i++) { const [x, y] = along(a, b, i / n); q.rect(Math.round(x), Math.round(y + Math.sin((i / n) * Math.PI) * sag), i % 4 < 2 ? 2 : 1, i % 4 < 2 ? 2 : 1, i % 4 < 2 ? hex('#b4bccb') : iron) }
      q.poly([[b[0] - dir * 2, b[1] - 1], [b[0] + dir * 3, b[1] - 2], [b[0] + dir * 8, b[1] - 1], [b[0] + dir * 14, b[1] - 6], [b[0] + dir * 11, b[1] + 2], [b[0] + dir * 5, b[1] + 3], [b[0] - dir * 2, b[1] + 3]], (_, y) => (y < b[1] + 1 ? STEEL : iron))
    }
    const tail = (q: Pixels, at: Pt[], dir: number) => { limb(q, at, 4.6, (x, y) => ((x + y + 90) % 4 < 1 ? hex('#7a5630') : tan), 2.6); const [x, y] = at[at.length - 1]; q.poly([[x - 2, y + 2], [x + 2, y + 2], [x + dir * 2, y - 4], [x - dir * 5, y - 9], [x - dir * 2, y - 3]], STEEL) }
    const slips = (q: Pixels, list: [number, number, number][]) => list.forEach(([x, y, l], i) => { const w = ((step + i) % 2); q.poly([[x, y], [x + 4, y], [x + 4 + w, y + l], [x + w, y + l]], i % 2 ? lit(slip, 1.25) : slip); for (let v = 2; v < l - 1; v += 2) q.rect(x + 1 + (w && v > l / 2 ? 1 : 0), y + v, 2, 1, hex('#7a3a1c')) })
    /** Locks that blow one way from the crown, each on its own wave. */
    const locks = (q: Pixels, x: number, y: number, dir: number, n: number, long: number, drop: number) => { for (let i = 0; i < n; i++) { const w = Math.sin(step * Math.PI / 2 + i * 1.3) * 2, l = long - Math.abs(i - 1.5) * 3, v = -7 + i * drop; limb(q, [[x + dir * i * 0.4, y + i * 1.5], [x + dir * l * 0.5, y + v * 0.7 + i * 1.4 - 2 + w * 0.4], [x + dir * l, y + v + i * 1.6 + w]], 5, i % 2 ? shade : fur, 1.2) } }
    if (side) {
      const sh: Pt = [cx + 4, 35 + d], hip: Pt = [cx - 9, 48 + d], hx = cx + 13, hy = 27 + d
      before(p, q => tail(q, [[cx - 12, 50 + d], [cx - 21, 57], [cx - 30, 54 - s], [cx - 33, 44 - s]], -1))
      before(p, q => { const h: Pt = [cx + 33, 43 - s]; sickle(q, h, 1); arm(q, [[sh[0] + 2, sh[1] + 2], [cx + 18, 47], h], 0.8) })
      before(p, q => leg(q, hip, [cx - 1 - s * 2, 54 + d], [cx - 7 - s * 5, 61], [cx - 3 - s * 6, foot - (s < 0 ? 2 : 0)], 0.72))
      before(p, q => { q.poly([[cx - 1, 29 + d], [cx + 9, 30 + d], [cx + 12, 38 + d], [cx + 3, 49 + d], [cx - 12, 54 + d], [cx - 15, 46 + d], [cx - 8, 36 + d]], (x, y) => ((x + y + 90) % 4 < 1 && y > 32 ? iron : deep)); q.poly([[cx - 15, 47 + d], [cx - 2, 50 + d], [cx - 5, 58 + d], [cx - 9, 55 + d], [cx - 15, 59 + d]], hood) }); slips(p, [[cx + 3, 40 + d, 7], [cx + 8, 38 + d, 8]])
      before(p, q => leg(q, [hip[0] + 1, hip[1] + 1], [cx + 1 + s * 2, 56 + d], [cx - 6 + s * 5, 62], [cx - 1 + s * 6, foot - (s > 0 ? 2 : 0)], 1))
      before(p, q => { orb(q, hx - 1, hy, 8, 8, fur); q.ellipse(hx - 6, hy - 3, 4, 4.4, pink); q.ellipse(hx - 6, hy - 2.6, 2.4, 2.8, hex('#8a5a4c')) })
      before(p, q => {
        q.poly([[hx - 3, hy - 5], [hx + 4, hy - 6], [hx + 10, hy - 2], [hx + 17, hy + 4], [hx + 15, hy + 7], [hx + 8, hy + 8], [hx + 3, hy + 13], [hx - 6, hy + 12], [hx - 8, hy + 6]], (x, y) => (y < hy - 2 || (x + y * 2 + 90) % 9 < 2 ? hide : hood)); q.rect(hx + 15, hy + 4, 2, 2, deep); q.rect(hx + 4, hy - 1, 4, 3, hex('#a81810')); q.rect(hx + 5, hy, 2, 1, hex('#ffd0a0')); q.poly([[hx, hy + 6], [hx + 3, hy + 6], [hx, hy + 11]], hex('#f0e0b0'))
      })
      before(p, q => locks(q, hx - 3, hy - 7, -1, 5, 32, 3))
      before(p, q => { const h: Pt = [cx - 15, 37 + d + s]; bar(q, [h[0] - 9, h[1] - 3], [h[0] + 7, h[1] + 2], 3, tan); arm(q, [[sh[0] - 3, sh[1] + 2], [cx - 7, 44 + d], h], 1); q.ellipse(sh[0] - 3, sh[1] + 1, 4.6, 4.2, hood) })
      before(p, q => chain(q, [cx - 24, 35 + d + s], [cx + 17 + s * 2, 63], 6, 1)); return
    }
    const hy = 27 + d
    const shaft = (q: Pixels) => { const h: Pt = [X(24), 44 - s]; sickle(q, h, e); arm(q, [[X(9), 36 + d], [X(16), 46 + d], h], back ? 1 : 0.88) }, hook = (q: Pixels) => { const h: Pt = [X(-23), 38 + s + d]; chain(q, [X(-31), 36 + s + d], [X(-22 - s * 3), 62], -2, -e); bar(q, [h[0] - e * 9, h[1] - 3], [h[0] + e * 6, h[1] + 2], 3, tan); arm(q, [[X(-9), 36 + d], [X(-15), 45 + d], h], back ? 0.88 : 1) }
    const tailed = (q: Pixels) => tail(q, [[X(3), 51 + d], [X(15), 62], [X(27), 63 - s], [X(34), 55 - s]], e)
    const stand = (q: Pixels) => { for (const u of [-1, 1]) leg(q, [cx + u * 5, 49 + d], [cx + u * 10, 55 + d], [cx + u * 7, 62], [cx + u * 9, foot - (s === -u ? 3 : 0)], u < 0 === !back ? 1 : 0.88) }
    const vest = (q: Pixels) => { q.poly([[cx - 10, 32 + d], [cx + 10, 32 + d], [cx + 8, 50 + d], [cx - 8, 50 + d]], (x, y) => ((x + y + 90) % 4 < 1 ? iron : deep)); q.poly([[cx - 8, 49 + d], [cx + 8, 49 + d], [cx + 6, 54 + d], [cx + 3, 61 + d], [cx, 56 + d], [cx - 3, 62 + d], [cx - 6, 54 + d]], hood) }, ear = (q: Pixels, u: number) => { q.ellipse(cx + u * 8.5, hy - 7, 4.4, 5, pink); if (!back) q.ellipse(cx + u * 8.5, hy - 6.6, 2.6, 3.2, hex('#8a5a4c')) }
    if (back) {
      before(p, hook); before(p, shaft); before(p, stand); before(p, vest); before(p, tailed); for (const u of [-9, 9]) before(p, q => q.ellipse(cx + u, 35 + d, 5, 4.4, hood))
      before(p, q => { ear(q, -1); ear(q, 1) }); before(p, q => { orb(q, cx, hy, 10, 10, fur); q.poly([[cx - 10, hy], [cx + 10, hy], [cx + 9, hy + 12], [cx + 5, hy + 18 + d], [cx + 2, hy + 13], [cx - 2, hy + 19], [cx - 5, hy + 14], [cx - 9, hy + 17 + d]], x => ((x + 90) % 4 < 1 ? shade : fur)) }); before(p, q => locks(q, cx, hy - 7, 1, 5, 30, 3)); return
    }
    before(p, tailed); before(p, q => locks(q, cx, hy - 7, -1, 5, 32, 3)); before(p, shaft); before(p, stand); before(p, vest); slips(p, [[cx - 8, 40 + d, 7], [cx - 2, 41 + d, 9], [cx + 4, 40 + d, 7]]); for (const u of [-9, 9]) before(p, q => q.ellipse(cx + u, 35 + d, 5, 4.4, hood))
    before(p, q => { ear(q, -1); ear(q, 1) })
    before(p, q => {
      // The head is turned a little, as far as it takes to see how long the snout is.
      orb(q, cx, hy, 9, 9, fur); q.poly([[cx - 8, hy - 3], [cx - 3, hy - 6], [cx + 4, hy - 6], [cx + 8, hy - 2], [cx + 10, hy + 4], [cx + 13, hy + 11], [cx + 11, hy + 14], [cx + 6, hy + 13], [cx, hy + 10], [cx - 7, hy + 7]], (x, y) => (y < hy - 3 || (x > cx + 1 + (y - hy) * 0.55 && x < cx + 4 + (y - hy) * 0.55) ? hide : hood)); q.rect(cx + 10, hy + 11, 3, 3, INK)
      q.poly([[cx - 8, hy + 5], [cx + 1, hy + 9], [cx - 1, hy + 15], [cx - 5, hy + 12], [cx - 9, hy + 14]], deep); q.poly([[cx - 6, hy + 5], [cx - 3, hy + 6], [cx - 6, hy + 11]], hex('#f0e0b0'))
      for (const x of [cx - 5, cx + 4]) { q.rect(x, hy, 4, 3, hex('#a81810')); q.rect(x + 1, hy + 1, 2, 1, hex('#ffd0a0')) }
      for (const [u, v] of [[-8, 4], [-5, 2], [-1, 1], [3, 2]]) q.line(cx + u, hy - 9 + Math.abs(u) * 0.3, cx + u - 1, hy - 7 + v, u % 2 ? fur : shade, 2)
    })
    before(p, hook)
  }, spark(p, view, step) {
    if (view === 'back') return
    // The smoke of her eyes, blown back with the hair.
    const d = sink(step), eyes: Pt[] = view === 'side' ? [[58, 27 + d]] : [[40, 27 + d], [49, 27 + d]]
    for (const [x, y] of eyes) for (let i = 0; i < 27; i++) { const v = y - i * 0.85 + Math.sin(i * 0.5 - step * Math.PI / 2) * 1.3, c = i < 7 ? hex('#ff5a30') : i < 15 ? hex('#e8281c') : hex('#9c1a1c'); for (let k = 0; k < (i < 4 ? 2 : i < 15 ? 3 : 2); k++) if (i < 15 || (i + step + k) % 3) p.set(x - i, Math.max(1, v + k), k === 2 ? hex('#9c1a1c') : c) }
  } },

  /** An ogre like a boulder leaning on his own club: a ridged skull sunk between the shoulders, red eyes and an underbite, plates on one shoulder, a string of teeth, a belt with a buckle as big as a plate. */
  heartlessHidetsugu: { w: 92, h: 68, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 38 : back ? 54 : 38, foot = 66, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const hide = hex('#9a9c7c'), pale = hex('#c6c6a2'), dim = hex('#686c56'), dark = hex('#3f4438'), steel = hex('#8e96a6'), iron = hex('#555c6e'), leather = hex('#a8622f'), umber = hex('#6e3b20'), red = hex('#b02c2a'), wood = hex('#7a5636'), horn = hex('#4a5048'), bone = hex('#f2e6c0')
    const muscle = (q: Pixels, x: number, y: number, rx: number, ry: number, t = 1) => q.ellipse(x, y, rx, ry, ball(lit(hide, t), x, y, rx, ry))
    const leg = (q: Pixels, x: number, y: number, t: number) => { bar(q, [x, 48], [x, y - 3], 13, lit(hide, t), 11); muscle(q, x, y - 8, 6, 6, t); q.rect(x - 7, y - 4, side ? 16 : 14, 4, lit(hide, t)); for (const u of side ? [4, 7] : [-6, -2, 2, 5]) q.rect(x + u, y - 2, 2, 2, lit(dark, t)) }
    const fist = (q: Pixels, x: number, y: number, t: number) => { muscle(q, x, y, 5.4, 4.8, t); for (const u of [-3, 0, 3]) q.rect(x + u - 0.5, y, 1, 3, lit(dim, t)) }
    // The club stands on its thick end, with hooked spikes all the way up it.
    const club = (q: Pixels, x: number, y: number) => {
      for (const [v, u] of [[20, 1], [24, -1], [29, 1], [33, -1]] as Pt[]) { const a = x + u * 3; q.poly([[a, y + v], [a + u * 5, y + v - 1], [a + u * 8, y + v - 7], [a + u * 7, y + v + 1], [a, y + v + 4]], horn); q.line(a + u * 5, y + v - 1, a + u * 7, y + v - 5, hex('#8d9488')) }
      bar(q, [x, y], [x, y + 39], 6, (a, b) => ((Math.round(a) * 3 + Math.floor(b / 5) * 2 + 90) % 7 < 2 ? lit(wood, 0.68) : a < x - 1 ? lit(wood, 1.2) : wood), 11); q.rect(x - 2, y + 15, 2, 2, horn); q.rect(x + 1, y + 28, 2, 2, horn)
    }
    const armor = (q: Pixels, x: number, y: number) => { for (const k of [2, 1, 0]) { const w = 7.5 + k * 1.3; q.ellipse(x - e * k * 1.2, y + k * 5, w, 5.2, (_, b) => (b > y + k * 5 + 3 ? iron : b < y + k * 5 - 2 ? lit(steel, 1.3) : steel)); q.rect(x - e * 4 - 0.5, y + k * 5 + 1, 2, 1, WHITE); q.rect(x + e * 3, y + k * 5 + 1, 1, 1, iron) } }
    const wrap = (q: Pixels, a: Pt, b: Pt) => bar(q, a, b, 10, (_, y) => (Math.round(y) % 3 < 1 ? lit(red, 0.66) : red), 9)
    const belt = (q: Pixels, l: number, w: number, buckle: number | null) => { q.rect(l, 46 + d, w, 6, leather); q.rect(l, 51 + d, w, 1, umber); q.rect(l, 46 + d, w, 1, lit(leather, 1.25)); for (let x = l + 2; x < l + w - 2; x += 5) q.rect(x, 48 + d, 2, 2, STEEL); if (buckle !== null) { q.ellipse(buckle, 49 + d, 5, 4, iron); q.ellipse(buckle, 49 + d, 4, 3, STEEL); q.rect(buckle - 2, 47 + d, 2, 1, WHITE) } }
    const teeth = (q: Pixels, list: Pt[]) => list.forEach(([x, y], i) => q.poly([[x - 1, y], [x + 1.4, y], [x + 0.6, y + (i % 2 ? 6 : 5)], [x - 0.6, y + (i % 2 ? 6 : 5)]], bone))
    if (side) {
      const hx = cx + 14, hy = 20 + d
      before(p, q => { const y = 24 - (s < 0 ? 2 : 0); club(q, cx + 36 + s * 2, y); limb(q, [[cx + 8, 26 + d], [cx + 21, 27 + d], [cx + 35 + s * 2, y]], 11, lit(hide, 0.78), 8); q.rect(cx + 27 + s, y - 2, 3, 8, lit(leather, 0.8)); fist(q, cx + 36 + s * 2, y - 1, 0.85) })
      before(p, q => leg(q, cx + 2 - s * 6, foot - (s < 0 ? 2 : 0), 0.72))
      before(p, q => { muscle(q, cx - 1, 41 + d, 15, 12); muscle(q, cx - 2, 27 + d, 17, 14); q.ellipse(cx + 8, 42 + d, 7, 7, pale); q.ellipse(cx + 6, 41.4 + d, 7.4, 7.2, hide) })
      for (const [x, y] of [[-15, 18], [-11, 14], [-6, 12]] as Pt[]) before(p, q => q.poly([[cx + x - 3, y + 4 + d], [cx + x - 4, y - 4 + d], [cx + x + 4, y + 2 + d]], horn))
      before(p, q => leg(q, cx - 2 + s * 6, foot - (s > 0 ? 2 : 0), 1)); before(p, q => { q.poly([[cx - 15, 50 + d], [cx + 13, 50 + d], [cx + 13 + s, 61], [cx + 4, 58], [cx - 5 + s, 62], [cx - 15, 57]], x => ((x + 90) % 7 < 2 ? umber : lit(leather, 0.85))); belt(q, cx - 16, 30, cx + 12) })
      before(p, q => {
        q.poly([[hx - 9, hy + 6], [hx - 9, hy - 6], [hx - 5, hy - 13], [hx, hy - 15], [hx + 6, hy - 9], [hx + 9, hy - 2], [hx + 13, hy + 2], [hx + 13, hy + 6], [hx + 9, hy + 11], [hx, hy + 12]], (x, y) => (y < hy - 4 && (Math.round(x * 0.8 + y * 0.5) + 90) % 5 < 1 ? dim : y < hy - 8 && x < hx + 3 ? pale : hide)); q.rect(hx + 4, hy - 3, 6, 2, dark); q.rect(hx + 6, hy - 1, 3, 2, hex('#ff3a1c')); q.rect(hx + 11, hy + 2, 2, 1, dark)
        q.poly([[hx + 1, hy + 5], [hx + 13, hy + 5], [hx + 12, hy + 9], [hx + 3, hy + 9]], INK); for (const u of [3, 6, 9]) { q.rect(hx + u, hy + 5, 2, 2, bone); q.rect(hx + u + 1, hy + 7, 2, 2, bone) } q.rect(hx - 6, hy, 3, 4, dim); q.poly([[hx - 6, hy - 4], [hx - 8, hy - 11], [hx - 3, hy - 6]], bone)
      })
      teeth(p, [[hx + 1, hy + 13], [hx + 4, hy + 14], [hx + 7, hy + 13]])
      before(p, q => { const g: Pt = [cx - 1 - s * 4, 51 + d]; limb(q, [[cx - 5, 28 + d], [cx - 8 - s, 39 + d]], 12, hide, 11); wrap(q, [cx - 8 - s, 40 + d], along([cx - 8, 40 + d], g, 0.9)); fist(q, g[0], g[1] + 1, 1); armor(q, cx - 5, 20 + d) }); return
    }
    const propped = (q: Pixels) => { const y = 21 - (s < 0 ? 2 : 0); club(q, X(38), y + 2); limb(q, [[X(16), 24 + d], [X(27), 24 + d], [X(37), y + 1]], 12, lit(hide, back ? 1 : 0.9), 8); muscle(q, X(24), 22 + d, 6, 5, back ? 1.05 : 0.95); q.rect(X(31) - 1.5, y - 3, 3, 8, leather); fist(q, X(38), y, back ? 1 : 0.92) }
    const hung = (q: Pixels) => { const g: Pt = [X(-22), 52 + d - s]; limb(q, [[X(-19), 27 + d], [X(-23), 38 + d]], 13, lit(hide, back ? 0.9 : 1), 11); wrap(q, [X(-23), 40 + d], [g[0], g[1] - 1]); fist(q, g[0], g[1] + 1, back ? 0.9 : 1) }
    const stand = (q: Pixels) => { leg(q, cx - 9, foot - (s > 0 ? 3 : 0), 0.95); leg(q, cx + 9, foot - (s < 0 ? 3 : 0), 0.82) }, skirt = (q: Pixels) => { q.poly([[cx - 15, 50 + d], [cx + 15, 50 + d], [cx + 13 + s, 58], [cx + 7, 56], [cx + 5 + s, 63], [cx - 5 + s, 64], [cx - 7, 56], [cx - 14 + s, 59]], x => ((x + 90) % 7 < 2 ? umber : lit(leather, 0.85))); belt(q, cx - 16, 32, back ? null : cx) }
    const barbs = (q: Pixels, list: [number, number, number][]) => list.forEach(([u, v, l]) => q.poly([[X(u) - 2, v + d], [X(u + l), v - 7 + d], [X(u) + 3, v + d]], horn))
    barbs(p, [[10, 14, 4], [15, 16, 5]])
    const trunk = (q: Pixels) => { muscle(q, cx, 41 + d, 17, 12); muscle(q, cx - 9, 27 + d, 14, 13); muscle(q, cx + 9, 27 + d, 14, 13, 0.93); q.rect(cx - 8, 20 + d, 16, 20, hide) }
    if (back) {
      before(p, propped); before(p, stand); before(p, q => { q.poly([[cx - 8, 16 + d], [cx - 5, 8 + d], [cx, 5 + d], [cx + 5, 8 + d], [cx + 8, 16 + d]], x => ((Math.abs(x + 0.5 - cx) + 0.5) % 4 < 1 ? dim : Math.abs(x - cx) < 4 ? pale : hide)) }); before(p, trunk); p.rect(cx - 1, 18 + d, 2, 26, dim); for (const u of [-1, 1]) { p.line(cx + u * 5, 24 + d, cx + u * 12, 33 + d, dim, 2); p.line(cx + u * 4, 39 + d, cx + u * 9, 43 + d, dim) }
      for (const y of [14, 20, 26, 32]) before(p, q => q.poly([[cx - 3, y + 5 + d], [cx, y - 3 + d], [cx + 3, y + 5 + d]], horn)); before(p, skirt); before(p, hung); before(p, q => armor(q, X(-19), 20 + d)); return
    }
    before(p, propped); before(p, stand); before(p, trunk); p.rect(cx - 1, 34 + d, 1, 11, dim); for (const u of [-1, 1]) { p.line(cx + u * 3, 38 + d, cx + u * 11, 36 + d, dim); p.line(cx + u * 4, 43 + d, cx + u * 9, 42 + d, dim) } p.ellipse(cx, 42.5 + d, 1.4, 1.2, dark)
    before(p, skirt); for (const u of [-1, 1]) for (let i = 0; i < 9; i++) if (i % 3 < 2) p.rect(cx + u * (13 - i * 0.5) - 1, 20 + i * 1.6 + d, 2, 1, i % 2 ? STEEL : iron)
    teeth(p, [[-9, 33], [-6, 35], [-3, 36], [0, 36.5], [3, 36], [6, 35], [9, 33]].map(([u, v]): Pt => [cx + u, v - 1 + d])); before(p, hung); before(p, q => armor(q, cx - 19, 20 + d))
    const hy = 21 + d
    before(p, q => {
      q.poly([[cx - 10, hy + 8], [cx - 10, hy], [cx - 8, hy - 8], [cx - 4, hy - 14], [cx, hy - 16], [cx + 4, hy - 14], [cx + 8, hy - 8], [cx + 10, hy], [cx + 10, hy + 8], [cx + 5, hy + 13], [cx - 5, hy + 13]], (x, y) => { const u = Math.abs(x + 0.5 - cx); const ridge = u / (1 + (y - hy + 16) * 0.55), top = y < hy - 4; return top && Math.abs(ridge - 0.55) < 0.12 || top && Math.abs(ridge - 1.1) < 0.1 ? dim : x > cx + 5 ? (top ? hide : dim) : y < hy - 7 && u < 5 ? pale : hide })
      q.poly([[cx - 8, hy - 4], [cx - 1, hy - 1], [cx + 1, hy - 1], [cx + 8, hy - 4], [cx + 8, hy - 1], [cx + 2, hy + 2], [cx - 2, hy + 2], [cx - 8, hy - 1]], dark); for (const x of [cx - 7, cx + 4]) { q.rect(x, hy - 1, 3, 2, hex('#ff3a1c')); q.rect(x + 1, hy - 1, 1, 1, hex('#ffc08a')) }
      q.rect(cx - 2, hy + 2, 4, 2, dim); q.rect(cx - 2, hy + 3, 1, 1, INK); q.rect(cx + 1, hy + 3, 1, 1, INK); q.poly([[cx - 7, hy + 4], [cx + 7, hy + 4], [cx + 8, hy + 11], [cx - 8, hy + 11]], INK); for (const u of [-4, 0, 3]) { q.rect(cx + u, hy + 4, 2, 2, bone); q.rect(cx + u, hy + 6, 1, 1, bone) } for (const u of [-5, -2, 1, 4]) { q.rect(cx + u, hy + 9, 2, 2, bone); q.rect(cx + u + 1, hy + 8, 1, 1, bone) } for (const u of [-7, 5]) { q.rect(cx + u, hy + 5, 2, 5, bone); q.rect(cx + u + (u < 0 ? 0 : 1), hy + 3, 1, 2, WHITE) }
    })
  } },

  /** A monk who is mostly shoulders, bald but for a black crescent of ink at the brow: bare fists, a long red skirt with a knotted sash, and a little gold censer that flies behind him on its cord, smoking. */
  iwamori: { w: 76, h: 62, body: 40, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 34 : back ? 41 : 35, foot = 60, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const skin = hex('#d8965a'), pale = hex('#f2c48a'), dim = hex('#9c5f38'), ink = hex('#2a2030'), red = hex('#c0392c'), deep = hex('#7c1f22'), cord = hex('#6b3f24'), smoke = hex('#eef0f6')
    const muscle = (q: Pixels, x: number, y: number, rx: number, ry: number, t = 1) => q.ellipse(x, y, rx, ry, ball(lit(skin, t), x, y, rx, ry))
    const fist = (q: Pixels, x: number, y: number, t: number, r = 4.4) => { muscle(q, x, y, r, r * 0.95, t); for (const v of [-1, 1]) q.rect(x + v * 1.5 - 0.5, y, 1, 2, lit(dim, t)) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number, r?: number) => { limb(q, [a, b], 8, lit(skin, t), 7); limb(q, [b, c], 7, lit(skin, t), 5); muscle(q, a[0], a[1], 5.6, 5.4, t); const m = along(a, b, 0.6); muscle(q, m[0], m[1], 4.4, 4, t); q.line(...along(b, c, 0.2), ...along(b, c, 0.6), lit(dim, t * 1.1)); fist(q, c[0], c[1], t, r) }
    const skirt = (q: Pixels, l: number, r: number, l1: number, r1: number) => { const y = 37 + d; q.poly([[l, y], [r, y], [r + 2, y + 8], [r1, foot - 5], [(l1 + r1) / 2 + s * 2, foot - 4], [l1, foot - 5], [l - 2, y + 8]], (a, b) => { const k = ((a + 0.5 - (l1 + r1) / 2) / (4 + (b - y) * 0.16) - s * 0.3 * ((b - y) / 20) + 40) % 1.5; return k < 0.3 ? deep : k > 1.1 ? lit(red, 1.18) : red }) }
    const censer = (q: Pixels, x: number, y: number) => { const w = Math.sin(step * Math.PI / 2) * 1.2; q.ellipse(x - e * 7, y + 3 + w, 4.4, 3.8, smoke); q.ellipse(x - e * 9, y - 1 - w, 3, 2.8, hex('#cfd6e2')); q.poly([[x - 4, y], [x, y - 5], [x + 4, y], [x + 3, y + 4], [x - 3, y + 4]], GOLD); q.rect(x - 4, y, 8, 1, hex('#8f6620')); q.rect(x - 1, y - 7, 2, 3, GOLD); q.rect(x - 1, y + 2, 2, 1, hex('#5a3a14')); q.rect(x - 2, y - 3, 1, 2, hex('#fff0a8')) }
    const feet = (q: Pixels, a: number, b: number, t: number) => { q.rect(a, b - 4, side ? 9 : 6, 3, lit(skin, t)); q.rect(a, b - 1, side ? 9 : 6, 1, cord) }
    if (side) {
      const hx = cx + 4, hy = 11 + d, c: Pt = [cx - 19, 10 + d + s]
      p.line(hx - 4, hy + 8, c[0] + 2, c[1] + 1, cord); p.line(cx - 7, 21 + d, c[0] + 1, c[1] + 4, cord); before(p, q => censer(q, ...c))
      before(p, q => arm(q, [cx + 5, 24 + d], [cx + 14, 30 + d - s], [cx + 26 + s * 2, 27 - s * 2], 0.84, 4.8))
      before(p, q => { feet(q, cx - 3 - s * 6, foot - (s < 0 ? 2 : 0), 0.75); feet(q, cx - 2 + s * 6, foot - (s > 0 ? 2 : 0), 1) }); before(p, q => skirt(q, cx - 7, cx + 7, cx - 11 - Math.abs(s) * 2, cx + 10 + Math.abs(s) * 2))
      before(p, q => { q.poly([[cx - 8, 20 + d], [cx + 6, 18 + d], [cx + 10, 25 + d], [cx + 7, 38 + d], [cx - 6, 38 + d]], slab(skin, cx - 8, 20)); muscle(q, cx - 2, 24 + d, 8, 7); q.ellipse(cx + 6, 25 + d, 4.4, 3.8, pale) }); for (const v of [31, 34]) p.rect(cx + 3, v + d, 5, 1, dim); before(p, q => { q.rect(cx - 7, 36 + d, 15, 4, lit(red, 1.1)); q.rect(cx - 7, 38 + d, 15, 1, deep); q.ellipse(cx + 7, 39 + d, 3, 2.6, lit(red, 1.2)) })
      before(p, q => { q.rect(hx - 4, hy + 5, 6, 7, lit(skin, 0.85)); q.ellipse(hx, hy, 7, 8, ball(skin, hx, hy, 7, 8)); q.poly([[hx + 3, hy + 1], [hx + 7, hy - 1], [hx + 9, hy + 3], [hx + 7, hy + 4], [hx + 6, hy + 8], [hx, hy + 8]], skin); q.rect(hx - 3, hy, 2, 4, pale); q.rect(hx - 2, hy + 1, 1, 2, dim) })
      p.rect(hx + 2, hy - 2, 5, 1, ink); p.rect(hx + 4, hy, 2, 2, ink); p.line(hx + 4, hy + 5, hx + 6, hy + 5, dim); p.poly([[hx, hy - 8], [hx + 5, hy - 6], [hx + 6, hy - 4], [hx + 2, hy - 4]], ink)
      before(p, q => arm(q, [cx - 2, 25 + d], [cx - 8 + s, 33 + d], [cx + 6 - s * 2, 33 + d], 1)); return
    }
    const c: Pt = [X(-19), 9 + d + s], hy = 11 + d, hx = cx
    const tied = (q: Pixels) => { q.line(X(-2), hy + 10, c[0], c[1] + 2, cord); q.line(X(-8), 20 + d, c[0] + e * 2, c[1] + 4, cord) }, jab = (q: Pixels) => arm(q, [X(12), 23 + d], [X(20), 30 + d], [X(28 + s), 35 + d + s * 2], back ? 1 : 0.9, 4.8), held = (q: Pixels) => arm(q, [X(-12), 23 + d], [X(-16), 33 + d], back ? [X(-9), 32 + d] : [X(-3), 31 + d + s], back ? 0.9 : 1)
    const walk = (q: Pixels) => { feet(q, cx - 8, foot - (s > 0 ? 2 : 0), 1); feet(q, cx + 2, foot - (s < 0 ? 2 : 0), 0.85) }, trunk = (q: Pixels) => q.poly([[cx - 12, 20 + d], [cx - 4, 17 + d], [cx + 4, 17 + d], [cx + 12, 20 + d], [cx + 11, 28 + d], [cx + 7, 38 + d], [cx - 7, 38 + d], [cx - 11, 28 + d]], slab(skin, cx - 12, 24)), sash = (q: Pixels) => { q.rect(cx - 8, 36 + d, 16, 4, lit(red, 1.1)); q.rect(cx - 8, 38 + d, 16, 1, deep) }
    const neck = (q: Pixels) => { q.rect(hx - 3, hy + 5, 6, 5, lit(skin, 0.82)); q.rect(hx - 4, hy + 9, 8, 1, lit(skin, 0.9)) }, skull = (q: Pixels) => { q.ellipse(hx - 7, hy + 1, 2, 2.6, skin); q.ellipse(hx + 7, hy + 1, 2, 2.6, lit(skin, 0.85)); q.ellipse(hx, hy - 0.5, 7, 8, ball(skin, hx, hy, 7, 8)) }
    if (back) {
      before(p, held); before(p, jab); before(p, walk); before(p, q => skirt(q, cx - 8, cx + 8, cx - 13 - d, cx + 13 + d)); before(p, trunk); p.rect(cx - 1, 20 + d, 1, 16, dim); for (const u of [-1, 1]) { p.line(cx + u * 4, 22 + d, cx + u * 9, 29 + d, dim); p.line(cx + u * 3, 31 + d, cx + u * 6, 34 + d, dim) } before(p, sash); neck(p); before(p, skull); p.rect(hx - 3, hy + 10, 6, 1, cord); tied(p); before(p, q => censer(q, ...c)); return
    }
    tied(p); before(p, q => censer(q, ...c)); before(p, jab); before(p, walk); before(p, q => skirt(q, cx - 8, cx + 8, cx - 13 - d, cx + 13 + d)); before(p, trunk)
    for (const u of [-1, 1]) { muscle(p, cx + u * 5.5, 24 + d, 5.4, 4, 1.06); p.line(cx + u * 2 - 0.5, 28 + d, cx + u * 9 - 0.5, 27 + d, dim) } p.rect(cx - 1, 21 + d, 1, 15, dim); for (const v of [31, 34]) for (const u of [-5, 2]) p.rect(cx + u, v + d, 3, 1, dim); p.line(cx - 4, 18 + d, cx - 1, 20 + d, cord); p.line(cx + 3, 18 + d, cx, 20 + d, cord)
    before(p, q => { sash(q); q.ellipse(cx + 1, 38.5 + d, 4, 3, lit(red, 1.2)); q.rect(cx, 37 + d, 1, 3, deep); q.poly([[cx - 1, 41 + d], [cx + 3, 41 + d], [cx + 4 + s, 49 + d], [cx + s, 48 + d]], lit(red, 1.15)) }); neck(p); before(p, skull)
    p.poly([[hx + 1, hy - 8], [hx + 4, hy - 7], [hx + 7, hy - 3], [hx + 5, hy - 3], [hx + 2, hy - 5]], ink); p.rect(hx - 5, hy - 2, 4, 1, ink); p.rect(hx + 1, hy - 2, 4, 1, ink); p.rect(hx - 4, hy, 3, 1, ink); p.rect(hx + 1, hy, 3, 1, ink); p.rect(hx - 3, hy + 1, 1, 1, ink); p.rect(hx + 2, hy + 1, 1, 1, ink); p.rect(hx - 1, hy, 2, 4, pale); p.rect(hx + 1, hy + 1, 1, 3, dim); p.rect(hx - 2, hy + 5, 4, 1, dim)
    before(p, held)
  } },
} satisfies Record<string, Beast>
