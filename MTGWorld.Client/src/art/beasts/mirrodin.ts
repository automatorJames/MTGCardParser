import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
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
/** A cut stone, longer than it is wide, with a light in it. */
const gem = (p: Pixels, x: number, y: number, rx: number, ry: number) => {
  p.poly([[x, y - ry - 1], [x + rx + 1, y], [x, y + ry + 1], [x - rx - 1, y]], hex('#b87a14')); p.poly([[x, y - ry], [x + rx, y], [x, y + ry], [x - rx, y]], hex('#ffc52e')); if (ry > 2) p.poly([[x - 0.4, y - ry * 0.6], [x + rx * 0.4, y], [x - 0.4, y + ry * 0.5], [x - rx * 0.5, y]], hex('#fff0a0'))
}

const PLATINUM = ['#fbfaf2', '#e3e3da', '#bcc2bd', '#87969a', '#4b666f', '#223a46', '#14222e'].map(hex)
/** Platinum that darkens toward its end: 0 is white, 1 is nearly black. */
const plate = (t: number): RGB => PLATINUM[Math.max(0, Math.min(6, Math.floor(t * 7)))]

/** Mirrodin. */
export const MIRRODIN = {
  /** A lion on two feet with a mane of silver braids and a low opinion of you: steel on his chest and shoulders, a violet coat open over the rest, and a pole with a crescent blade. */
  leoninAbunas: { w: 74, h: 66, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 33 : back ? 42 : 32, foot = 64, s = legs(step), d = sink(step), top = foot - 33 + d, hip = foot - 16
    const fur = hex('#d08f58'), dark = hex('#8c5430'), pale = hex('#f0cf9c'), steel = hex('#a9b1c4'), dim = hex('#656c84'), violet = hex('#6a45b0'), deep = hex('#432a7c'), silver = hex('#d5d8e2'), cloth = hex('#4a4058'), X = (u: number) => cx + e * u
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; limb(q, [[x, hip], [(x + x1) / 2 + (side ? 1.5 : 0), hip + 6], [x1, f - 4]], 6.4, lit(cloth, t), 4.6); q.rect(x1 - 2.5, f - 7, 5, 3, lit(steel, t)); const l = side ? x1 - 3 : x1 - 3.5; q.rect(l, f - 3, side ? 8 : 7, 3, lit(fur, t)); q.rect(l + 1, f - 4, 5, 1, lit(fur, t)); for (const u of side ? [4, 6] : [2, 4]) q.rect(l + u, f - 2, 1, 2, lit(dark, t)) }
    const sleeve = (q: Pixels, at: Pt[], t: number) => {
      limb(q, at, 6, lit(steel, t), 4.4); const [a, b, c] = at
      for (const k of [0.45, 0.8]) q.line(a[0] + (b[0] - a[0]) * k - 2, a[1] + (b[1] - a[1]) * k, a[0] + (b[0] - a[0]) * k + 2, a[1] + (b[1] - a[1]) * k, lit(dim, t)); bar(q, b, c, 4, lit(fur, t), 3.4); q.ellipse(b[0], b[1], 2.6, 2.6, lit(steel, t * 1.1))
      const m: Pt = [b[0] + (c[0] - b[0]) * 0.72, b[1] + (c[1] - b[1]) * 0.72]; bar(q, m, c, 5, lit(steel, t), 5); q.ellipse(c[0], c[1], 2.7, 2.7, lit(fur, t * 1.08))
    }
    const shoulder = (q: Pixels, x: number, y: number, r: number, t: number) => { q.ellipse(x, y, r, 4.6, ball(lit(steel, t), x, y, r, 4.6)); q.line(x - r + 1, y + 2, x + r - 2, y + 2, lit(dim, t)); q.rect(x - 1, y - 3, 2, 1, WHITE) }
    const pole = (q: Pixels, x: number, lean: number) => {
      const t: Pt = [x + lean, 13 + d]; bar(q, [x, foot - 1 - d], t, 2.4, hex('#5d463c')); q.rect(t[0] - 2, t[1] + 2, 4, 3, GOLD); q.rect(x - 1, foot - 4 - d, 3, 2, GOLD)
      // The crescent, hollow side down.
      q.poly([[t[0] - e * 2, t[1] + 2], [t[0] - e * 2, t[1] - 4], [t[0] + e * 2, t[1] - 9], [t[0] + e * 8, t[1] - 10], [t[0] + e * 13, t[1] - 6], [t[0] + e * 15, t[1] + 3], [t[0] + e * 10, t[1] - 3], [t[0] + e * 5, t[1] - 3], [t[0] + e * 2, t[1] + 2]], (_, y) => (y < t[1] - 6 ? WHITE : y < t[1] - 3 ? STEEL : hex('#98a2b8'))); q.poly([[t[0] - e, t[1] - 4], [t[0] - e * 6, t[1] - 5], [t[0] - e, t[1] + 1]], STEEL)
    }
    const tail = (q: Pixels, x: number, dir: number) => { const y = hip + 1; limb(q, [[x, y], [x + dir * 6, y + 5], [x + dir * (9 + s), y + 1], [x + dir * (10 + s * 2), y - 5]], 2.6, fur, 2); q.ellipse(x + dir * (10 + s * 2), y - 7, 2.6, 3.4, silver); q.rect(x + dir * (10 + s * 2), y - 8, 2, 4, steel) }
    // A braid: pale and dark by turns, with a steel bead at its end.
    const braid = (q: Pixels, x: number, y: number, x1: number, long: number) => { for (let i = 0; i <= long; i++) q.rect(Math.round(x + ((x1 - x) * i) / long), y + i, 2, 1, i >= long - 1 ? dim : (i + (Math.round(x) % 2) * 2) % 4 === 3 ? dim : Math.round(x) % 2 ? steel : silver) }
    const ear = (q: Pixels, x: number, y: number, dir: number, t: number) => { q.poly([[x - 3, y + 3], [x + dir * 5, y - 6], [x + 3, y + 3]], lit(steel, t)); q.poly([[x - 1, y + 2], [x + dir * 3, y - 3], [x + 1, y + 2]], lit(dark, t)) }
    if (side) {
      tail(p, cx - 5, -1)
      before(p, q => leg(q, cx - 1, cx - 1 - s * 5, s < 0 ? 1 : 0, 0.72)); before(p, q => { pole(q, cx + 15, 2); sleeve(q, [[cx + 3, top + 4], [cx + 8, top + 11], [cx + 15, top + 9]], 0.8) })
      before(p, q => leg(q, cx, cx + s * 5, s > 0 ? 1 : 0, 1))
      p.poly([[cx - 7, top + 2], [cx + 5, top + 1], [cx + 8, top + 6], [cx + 6, hip + 1], [cx - 6, hip + 1]], fur); p.poly([[cx - 6, top + 1], [cx + 5, top], [cx + 9, top + 5], [cx + 7, top + 9], [cx - 6, top + 9]], slab(steel, cx - 6, 15)); p.line(cx + 3, top + 12, cx + 6, top + 12, dark); p.rect(cx - 5, hip - 1, 12, 3, hex('#5a3a22')); p.rect(cx + 4, hip - 1, 3, 3, GOLD)
      before(p, q => { q.poly([[cx - 8, top + 2], [cx + 2, top + 2], [cx + 3, hip - 4], [cx + 3 - s, foot - 9], [cx - 4, foot - 6], [cx - 13 - d * 2, foot - 7 - d], [cx - 9, hip - 4]], x => (x < cx - 6 ? deep : (x + 90) % 5 < 1 ? deep : violet)) })
      before(p, q => { sleeve(q, [[cx - 2, top + 4], [cx - 4 - s, top + 12], [cx - 1 - s * 3, top + 18]], 1); shoulder(q, cx - 2, top + 3, 5.5, 1) })
      const hx = cx + 3, hy = top - 7
      before(p, q => {
        ear(q, hx - 2, hy - 8, -1, 1); q.poly([[hx + 3, hy - 9], [hx + 7, hy - 4], [hx + 7, hy], [hx + 11, hy + 1], [hx + 11, hy + 5], [hx + 6, hy + 8], [hx - 2, hy + 7], [hx - 4, hy - 7]], fur); q.rect(hx + 7, hy + 1, 4, 4, pale); q.rect(hx + 10, hy, 2, 2, hex('#6b3430')); q.line(hx + 7, hy + 5, hx + 10, hy + 4, INK)
        q.poly([[hx + 2, hy + 6], [hx + 9, hy + 6], [hx + 8, hy + 10], [hx + 4, hy + 13]], silver); q.rect(hx + 4, hy - 2, 3, 2, hex('#ffd84a')); q.rect(hx + 5, hy - 2, 1, 2, INK); q.line(hx + 2, hy - 5, hx + 7, hy - 2, dark); q.line(hx + 2, hy - 4, hx + 6, hy - 3, dark)
        q.poly([[hx + 3, hy - 10], [hx - 3, hy - 10], [hx - 8, hy - 6], [hx - 10, hy + 2], [hx - 9, hy + 8], [hx, hy + 9], [hx + 2, hy + 3], [hx + 1, hy - 3]], steel); for (let i = 0; i < 5; i++) braid(q, hx - 1 - i * 1.4, hy - 8 + i, hx + 1 - i * 3 - s * 0.6, 20 - i * 2)
      })
      before(p, q => ear(q, hx - 1, hy - 9, -1, 1.1)); return
    }
    if (!back) tail(p, cx - 6, -1)
    // The coat hangs behind the legs.
    p.poly([[cx - 9, top + 3], [cx + 9, top + 3], [cx + 12 + d, foot - 6], [cx + 5, foot - 8], [cx - 5, foot - 8], [cx - 12 - d, foot - 6]], x => ((x + 90) % 5 < 2 ? lit(deep, 0.8) : deep))
    before(p, q => { leg(q, cx - 4, cx - 5, s > 0 ? 3 : 0, back ? 0.85 : 1); leg(q, cx + 4, cx + 5, s < 0 ? 3 : 0, back ? 1 : 0.85) })
    const armed = (q: Pixels) => { pole(q, X(21), e * 1); sleeve(q, [[X(10), top + 4], [X(15), top + 12], [X(21), top + 10 - s]], back ? 1 : 0.86) }, idle = (q: Pixels) => sleeve(q, [[X(-10), top + 4], [X(-14), top + 11], [X(-13), top + 19 - s]], back ? 0.86 : 1)
    if (back) {
      before(p, armed); before(p, idle)
      before(p, q => { q.poly([[cx - 9, top + 1], [cx + 9, top + 1], [cx + 8, hip - 3], [cx + 12 + d, foot - 6], [cx + 6, foot - 7 - d], [cx + 1, foot - 5], [cx - 5, foot - 7], [cx - 12 - d, foot - 6], [cx - 8, hip - 3]], (x, y) => ((x + 92 + (y > hip ? s : 0)) % 6 < 1 ? deep : x > cx + 5 ? lit(violet, 0.82) : violet)) })
      before(p, q => { limb(q, [[cx, hip + 1], [cx + 1 + s, hip + 6], [cx + 4 + s * 2, hip + 9], [cx + 8 + s * 2, hip + 7]], 2.6, fur, 2); q.ellipse(cx + 10 + s * 2, hip + 5, 2.6, 3.2, silver) }); before(p, q => { shoulder(q, cx - 9, top + 3, 5.5, 1); shoulder(q, cx + 9, top + 3, 5.5, 0.86) })
      const hy = top - 7
      before(p, q => { ear(q, cx - 7, hy - 6, -1, 1); ear(q, cx + 7, hy - 6, 1, 0.86); q.ellipse(cx, hy, 10, 10, steel); for (const u of [-9, -6, -3, 0, 3, 6]) braid(q, cx + u * 0.75, hy - 8 + Math.abs(u + 1) * 0.5, cx + u * 1.15 + s * 0.6, 23 - Math.round(Math.abs(u + 1) * 0.8)); q.rect(cx - 4, hy - 10, 8, 2, silver) }); return
    }
    p.poly([[cx - 8, top], [cx + 8, top], [cx + 6, hip], [cx - 6, hip]], slab(fur, cx - 7, 14)); for (const v of [10, 13]) p.rect(cx - 4, top + v, 8, 1, dark); p.rect(cx - 1, top + 9, 1, 7, dark)
    p.poly([[cx - 9, top], [cx + 9, top], [cx + 7, top + 8], [cx + 2, top + 9], [cx, top + 7], [cx - 2, top + 9], [cx - 7, top + 8]], slab(steel, cx - 8, 16)); p.rect(cx - 1, top + 2, 1, 6, dim); p.rect(cx - 5, top + 5, 2, 1, WHITE); p.rect(cx - 7, hip - 2, 14, 3, hex('#5a3a22')); p.rect(cx - 2, hip - 2, 4, 3, GOLD); p.rect(cx - 1, hip - 1, 2, 1, hex('#5a3a22'))
    before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u * 10, top + 2], [cx + u * 6, top + 2], [cx + u * 7, hip - 2], [cx + u * 6, foot - 8], [cx + u * (12 + d), foot - 6], [cx + u * 10, hip]], x => (Math.abs(x + 0.5 - cx) < 8 ? lit(violet, 1.15) : u > 0 ? lit(violet, 0.85) : violet)) })
    before(p, idle); before(p, armed); before(p, q => { shoulder(q, cx - 10, top + 3, 5.5, 1); shoulder(q, cx + 10, top + 3, 5.5, 0.86) })
    const hy = top - 7
    before(p, q => { ear(q, cx - 8, hy - 6, -1, 1); ear(q, cx + 8, hy - 6, 1, 0.86); q.ellipse(cx, hy, 10.5, 10, steel); for (const u of [-1, 1]) for (let i = 0; i < 4; i++) braid(q, cx + u * (4 + i * 1.6) - 1, hy - 7 + i, cx + u * (6 + i * 2.1) - 1 + s * 0.6, 21 - i * 3) })
    p.poly([[cx - 6, hy - 6], [cx + 6, hy - 6], [cx + 7, hy], [cx + 5, hy + 7], [cx - 5, hy + 7], [cx - 7, hy]], slab(fur, cx - 7, 14)); p.rect(cx - 3, hy - 9, 6, 3, silver); p.rect(cx - 1, hy - 6, 2, 6, lit(fur, 1.25)); p.rect(cx - 4, hy + 2, 8, 4, pale); p.rect(cx - 2, hy, 4, 2, hex('#6b3430')); p.rect(cx - 1, hy + 2, 2, 2, hex('#6b3430')); p.rect(cx - 3, hy + 4, 6, 1, INK); p.set(cx - 4, hy + 5, INK); p.set(cx + 3, hy + 5, INK)
    p.poly([[cx - 5, hy + 6], [cx + 5, hy + 6], [cx + 3, hy + 11], [cx, hy + 13], [cx - 3, hy + 11]], x => ((x + 90) % 3 < 1 ? steel : silver)); for (const u of [-1, 1]) { const x = u < 0 ? cx - 5 : cx + 2; p.rect(x, hy - 2, 3, 2, hex('#ffd84a')); p.rect(u < 0 ? x + 1 : x + 1, hy - 2, 1, 2, INK); p.line(cx + u * 6 - 0.5, hy - 5, cx + u * 2 - 0.5, hy - 3, dark, 1); p.line(cx + u * 6 - 0.5, hy - 4, cx + u * 2 - 0.5, hy - 2.6, dark, 1) }
  } },

  /** A whale of a machine with the body of a goldfish: a riveted head, plates like petals down its back, a tail of gauze, and a beam from its mouth up which small works of metal float to be eaten. */
  broodstar: { w: 96, h: 72, body: 44, flies: true, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 48, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4]
    const iron = hex('#8189a6'), dim = hex('#525877'), night = hex('#262a42'), shine = hex('#c9d0e4'), amber = hex('#e0a23c'), rust = hex('#a86a34'), yolk = hex('#f4cf6c'), fin = hex('#f08a2c'), gauze = hex('#a7a6de'), mist = hex('#d2d2f4'), cord = hex('#2a2030')
    const scale: Fill = (x, y) => ((x * 3 + y * 5 + 400) % 17 < 3 ? rust : (x + y * 2 + 400) % 11 < 3 ? yolk : amber)
    // A petal of plate, from its root out to a round end, with a row of studs.
    const petal = (q: Pixels, [x, y]: Pt, [x1, y1]: Pt, wide: number, t: number) => {
      const m: Pt = [x + (x1 - x) * 0.62, y + (y1 - y) * 0.62]; bar(q, [x, y], m, 3, lit(iron, t), wide); q.ellipse(m[0], m[1], wide / 2, wide / 2, lit(iron, t)); bar(q, m, [x1, y1], wide, lit(iron, t), wide * 0.55); q.ellipse(x1, y1, wide * 0.3, wide * 0.3, lit(iron, t))
      q.line(x + (x1 - x) * 0.25 - 1, y + (y1 - y) * 0.25 - 1, x1 - 1, y1 - 1, lit(shine, t)); for (const k of [0.5, 0.75]) q.rect(x + (x1 - x) * k + 1, y + (y1 - y) * k + 1, 1, 1, lit(night, t))
    }
    const cords = (q: Pixels, x: number, y: number, n: number, long: number) => { for (let i = 0; i < n; i++) { let u = x + (i - (n - 1) / 2) * 2.4; const l = long - (i % 2) * 4; for (let k = 0; k < l; k++) { q.rect(Math.round(u + Math.sin(k * 0.55 + i * 2 + step * 1.57) * (k / l) * 2.4), y + k, k < l * 0.5 ? 2 : 1, 1, i % 2 ? cord : lit(cord, 1.15)); u += (i - (n - 1) / 2) * 0.12 } } }
    const stud = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r + 1, r + 1, night); q.ellipse(x, y, r, r, WHITE); q.rect(x, y, r > 2 ? 2 : 1, 1, hex('#9fc4ee')); if (r > 2) q.rect(x, y + 1, 1, 1, hex('#9fc4ee')) }
    const eye = (q: Pixels, x: number, y: number, r: number, look: number) => { q.ellipse(x, y, r + 2, r + 2, dim); q.ellipse(x, y, r + 1, r + 1, shine); q.ellipse(x, y, r, r, WHITE); q.ellipse(x + look, y + 1, r * 0.55, r * 0.55, INK); q.rect(x + look - 1, y - 0.5, 1, 1, WHITE) }
    const spines = (q: Pixels, list: [Pt, Pt][]) => list.forEach(([a, b], i) => { bar(q, a, [b[0] + w * 0.4, b[1]], 5, i % 2 ? fin : lit(fin, 0.85), 1.6); q.line(a[0], a[1], b[0] + w * 0.4, b[1], yolk) })
    if (side) {
      // The tail, all gauze; then the gold of the body, curved like a fish's that is turning.
      p.poly([[22, 34 + w], [13, 20 + w], [5, 14 + w * 1.5], [3, 22 + w * 1.5], [7, 33 + w], [3, 44 + w * 1.5], [7, 54 + w * 1.5], [15, 47 + w], [24, 41 + w]], (x, y) => ((Math.round(x * 0.5) + Math.round(Math.abs(y - 34 - w) * 0.9) + 60) % 5 < 1 ? hex('#7c7cc0') : x < 9 ? mist : gauze))
      spines(p, [[[56, 20 + d], [44, 5 + d]], [[60, 18 + d], [52, 3 + d]], [[64, 17 + d], [60, 3 + d]]])
      limb(p, [[20, 37 + w], [28, 35 + w * 0.5], [37, 35 + d], [47, 36 + d], [58, 34 + d]], 9, scale, 26); p.poly([[40, 46 + d], [60, 47 + d], [56, 51 + d], [47, 50 + d]], yolk)
      spines(p, [[[34, 41 + d], [26, 50 + w]], [[38, 43 + d], [33, 53 + w]]])
      for (const [a, b, k] of [[[32, 30], [14, 24 + w * 0.5], 7], [[38, 28], [22, 15], 8], [[46, 26], [32, 11], 9]] as [Pt, Pt, number][]) before(p, q => petal(q, [a[0], a[1] + d], [b[0], b[1] + d], k, 1))
      before(p, q => petal(q, [44, 34 + d], [34, 48 + d + s], 8, 0.9)); cords(p, 35, 52 + d, 3, 11)
      const hx = 68, hy = 28 + d
      before(p, q => {
        q.poly([[hx - 14, hy - 4], [hx - 10, hy - 14], [hx, hy - 19], [hx + 11, hy - 16], [hx + 19, hy - 7], [hx + 22, hy + 3], [hx + 20, hy + 11], [hx + 2, hy + 12], [hx - 10, hy + 9]], ball(iron, hx + 3, hy - 3, 19, 16))
        for (const k of [0, 5, 10]) { q.line(hx - 9 + k, hy - 14 - (k ? 3 : 0), hx - 3 + k, hy - 5, dim); q.line(hx - 8 + k, hy - 14 - (k ? 3 : 0), hx - 2 + k, hy - 5, shine) } q.line(hx + 4, hy - 5, hx + 19, hy - 6, dim)
      })
      p.poly([[hx + 1, hy + 9], [hx + 22, hy + 8], [hx + 21, hy + 13], [hx + 2, hy + 14]], night); for (let i = 0; i < 7; i++) p.rect(hx + 3 + i * 2.7, hy + 9, 1.6, 3, yolk); p.line(hx + 1, hy + 8, hx + 21, hy + 7, yolk)
      before(p, q => q.poly([[hx - 3, hy + 11], [hx + 3, hy + 13], [hx + 3, hy + 19], [hx - 8, hy + 15], [hx - 12, hy + 8]], scale))
      for (const [u, v, r] of [[10, 0, 1.8], [15, 1, 1.6], [19, 0, 1.3], [12, -9, 1.2]]) stud(p, hx + u, hy + v, r)
      before(p, q => { q.ellipse(hx - 2, hy + 3, 9, 8, iron); eye(q, hx - 1, hy + 2, 4.4, 1.4) }); cords(p, hx - 5, hy + 12, 4, 16)
      before(p, q => petal(q, [hx - 8, hy - 8], [hx - 20, hy - 20 + s], 9, 1.05)); return
    }
    const hy = 28 + d
    if (back) {
      for (const e of [-1, 1]) { petal(p, [cx + e * 14, hy - 2], [cx + e * 32, hy - 16 - s * e], 10, e < 0 ? 1 : 0.85); petal(p, [cx + e * 14, hy + 4], [cx + e * 37, hy - 2], 9, e < 0 ? 0.95 : 0.8); before(p, q => orb(q, cx + e * 20, hy + 6, 7, 8, lit(iron, e < 0 ? 1 : 0.85))); cords(p, cx + e * 20, hy + 13, 4, 16) }
      spines(p, [[[cx - 8, hy - 12], [cx - 13, hy - 23]], [[cx + 8, hy - 12], [cx + 13, hy - 23]], [[cx, hy - 14], [cx, hy - 26]]]); before(p, q => orb(q, cx, hy, 20, 17, iron)); for (const v of [-11, -6]) p.line(cx - 15, hy + v + 4, cx + 15, hy + v + 4, dim)
      before(p, q => { q.ellipse(cx, hy + 5, 14, 14, scale); q.ellipse(cx, hy + 1, 9, 7, (x, y) => ((x * 3 + y * 5 + 400) % 17 < 3 ? amber : yolk)) })
      for (const e of [-1, 1]) before(p, q => petal(q, [cx + e * 5, hy + 1], [cx + e * 17, hy - 12 + s], 8, e < 0 ? 1.05 : 0.9)); before(p, q => petal(q, [cx, hy + 4], [cx, hy - 14], 9, 1))
      // The tail comes toward you and hangs.
      before(p, q => { limb(q, [[cx, hy + 8], [cx + w, hy + 16], [cx + w * 1.5, hy + 22]], 13, scale, 7); q.poly([[cx + w * 1.5 - 3, hy + 21], [cx + w * 1.5 + 3, hy + 21], [cx + 15 + w * 2, hy + 29], [cx + 20 + w * 2, hy + 40], [cx + 9 + w * 2, hy + 37], [cx + w * 2, hy + 33], [cx - 9 + w * 2, hy + 37], [cx - 20 + w * 2, hy + 40], [cx - 15 + w * 2, hy + 29]], (x, y) => ((Math.abs(Math.round(x - cx - w * 2)) + Math.round((y - hy) * 0.5) * 2) % 7 < 1 ? hex('#7c7cc0') : y > hy + 34 ? mist : gauze)) }); return
    }
    p.poly([[cx - 12, hy - 8], [cx - 30 + w, hy - 22], [cx - 24 + w, hy - 26], [cx - 4, hy - 14]], gauze)
    spines(p, [[[cx - 10, hy - 12], [cx - 17, hy - 24]], [[cx + 10, hy - 12], [cx + 17, hy - 24]], [[cx - 4, hy - 14], [cx - 7, hy - 26]], [[cx + 4, hy - 14], [cx + 7, hy - 26]]])
    for (const e of [-1, 1]) { const t = e < 0 ? 1 : 0.84; before(p, q => petal(q, [cx + e * 14, hy - 4], [cx + e * 31, hy - 20 - s * e], 11, t)); before(p, q => petal(q, [cx + e * 16, hy + 2], [cx + e * 40, hy - 5 - s * e], 9, t * 0.95)) }
    p.ellipse(cx, hy + 9, 17, 13, scale)
    before(p, q => { q.ellipse(cx, hy - 1, 21, 17, ball(iron, cx, hy - 1, 21, 17)); for (const v of [-12, -8, -4]) { const r = 21 * Math.sqrt(1 - ((v - 1) / 17) ** 2); for (let x = -r + 1; x < r - 1; x++) { const y = hy + v + (x / r) ** 2 * 5; q.set(cx + x, y, dim); q.set(cx + x, y + 1, shine) } } })
    for (const [u, v, r] of [[-5, 4, 2.05], [5, 4, 2.05], [-11, 4, 1.6], [11, 4, 1.6], [0, 1, 1.1], [-8, -1, 1.1], [8, -1, 1.1]]) stud(p, cx + u, hy + v, r)
    p.ellipse(cx, hy + 13, 15, 5, night); p.line(cx - 14, hy + 10, cx + 13, hy + 10, yolk, 1); for (let i = 0; i < 9; i++) p.rect(cx - 12 + i * 2.8, hy + 11, 1.6, i % 2 ? 2 : 3, yolk)
    for (const e of [-1, 1]) { before(p, q => { orb(q, cx + e * 22, hy + 5, 8.5, 9, lit(iron, e < 0 ? 1 : 0.86)); eye(q, cx + e * 22, hy + 3, 4.6, -e * 1.2) }); cords(p, cx + e * 22, hy + 14, 5, 19) }
  }, spark(p, view, step) {
    if (view === 'back') return
    const side = view === 'side', cx = side ? 80 : 48, y0 = 40 + sink(step), half = side ? 7 : 9, t = step % 4
    for (let y = y0; y < 71; y++) { const w = half + (y - y0) * (side ? 0.16 : 0.2) + ((y + step) % 4 < 2 ? 0 : 0.6); for (let x = Math.ceil(-w); x < w; x++) { const k = Math.abs(x + 0.5) / w; if (k > 0.82 && (x + y + step) % 2) continue; p.set(cx + x, y, k > 0.82 ? hex('#8fc8f8') : k > 0.62 ? hex('#cdeaff') : hex('#f8fdff')) } }
    // What is on its way up: a cog, a small myr, a nut.
    const blue = hex('#3c5c94'), lines = [[' # # ', '#####', '## ##', '#####', ' # # '], ['##', '##', ' #####', '  ### ', '  # # '], [' ## ', '#  #', ' ## ']]
    lines.forEach((l, i) => { const y = 64 - ((i * 9 + t * 2.25) % 27), x = cx + [-5, 0, 2][i] + (side ? 1 : 0); l.forEach((r, v) => { if (y + v > y0) [...r].forEach((c, u) => { if (c === '#') p.set(x + u, y + v, blue) }) }) })
  } },

  /** White as a candle and very pleased about it: horns like a crown, a smirk, one hand behind his head, and wings he wears like a cloak in rags. */
  reiverDemon: { w: 94, h: 80, body: 42, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 47, s = legs(step), d = sink(step), up = [0, 3, 1, -3][step % 4], top = 34 + d, X = (u: number) => cx + e * u
    const skin = hex('#dcdde8'), dim = hex('#9a9ab4'), sail = hex('#4a3354'), deep = hex('#2f2038'), fold = hex('#6e4f78'), horn = hex('#e9cf7c'), bone = hex('#fff6d0'), gold = hex('#e0a024'), robe = hex('#3a2436')
    /** A wing like a cloak: up to a hooked wrist, out, and down in tatters. `wide` is how far it goes, `low` how deep it hangs. */
    const wing = (q: Pixels, x: number, y: number, dir: number, wide: number, low: number, t: number) => {
      const at = (u: number, v: number): Pt => [x + dir * u * wide, y + v - up * u], wrist = at(0.42, -27), rim: Pt[] = [at(0, 0), at(0.16, -17), wrist, at(0.68, -19), at(0.88, -3), at(1, 14), at(0.9, 12), at(0.86, 20), at(0.78, 14), at(0.7, low - 5), at(0.62, low - 14), at(0.5, low), at(0.42, low - 10), at(0.3, low - 2), at(0.2, low - 12), at(0.05, low - 8)]
      const ribs: Pt[] = [at(0.86, 18), at(0.68, low - 7), at(0.48, low - 2), at(0.28, low - 4)]
      q.poly(rim, (a, b) => { const k = Math.atan2(b - wrist[1], (a - wrist[0]) * dir); return lit((k * 14 + 60) % 5 < 1.3 ? fold : (k * 14 + 60) % 5 > 3.6 ? deep : sail, t) })
      for (const r of ribs) q.line(wrist[0], wrist[1], r[0], r[1], lit(deep, t)); bar(q, at(0, 0), at(0.16, -17), 4, lit(fold, t), 3.4); bar(q, at(0.16, -17), wrist, 3.4, lit(fold, t), 3); bar(q, wrist, at(0.68, -19), 2.6, lit(fold, t), 2); bar(q, at(0.68, -19), at(0.88, -3), 2, lit(fold, t), 1.6)
      q.poly([[wrist[0] - dir * 2, wrist[1] + 2], [wrist[0] - dir, wrist[1] - 3], [wrist[0] + dir * 3, wrist[1] - 6], [wrist[0] + dir * 8, wrist[1] - 5], [wrist[0] + dir * 11, wrist[1] - 1], [wrist[0] + dir * 6, wrist[1] - 3], [wrist[0] + dir * 2, wrist[1] + 2]], lit(horn, t))
    }
    const claws = (q: Pixels, [x, y]: Pt, tips: Pt[], t: number) => { q.ellipse(x, y, 3, 3, lit(skin, t)); for (const [u, v] of tips) { q.line(x + u * 0.3 - 0.5, y + v * 0.3, x + u * 0.8 - 0.5, y + v * 0.8, lit(skin, t * 1.1)); q.line(x + u * 0.8 - 0.5, y + v * 0.8, x + u * 1.25 - 0.5, y + v * 1.1, horn) } }
    // From the hips down he is a dark train that never quite touches the ground.
    const train = (q: Pixels, x: number, lean: number) => { const y = top + 18; q.poly([[x - 6, y - 2], [x + 6, y - 2], [x + 8, y + 9], [x + 9 + lean, y + 19], [x + 12 + lean * 2, y + 26 - d], [x + 5 + lean, y + 22], [x + 2 + lean + s, y + 27 - d], [x - 2 + lean, y + 22], [x - 7 + lean + s, y + 26 - d], [x - 7 + lean * 0.6, y + 18], [x - 8, y + 9]], a => ((a - s + 90) % 6 < 1 ? fold : (a + 90) % 6 > 3 ? lit(robe, 0.7) : robe)) }
    const crown = (q: Pixels, x: number, y: number, dir: number, t: number) => { q.poly([[x - 2.5, y + 2], [x + dir * 2 - 3, y - 6], [x + dir * 4, y - 14], [x + dir * 3 + 2, y - 6], [x + 3, y + 2]], lit(horn, t)); q.line(x + dir, y, x + dir * 2, y - 7, lit(hex('#8a5c28'), t)); q.line(x + dir * 2, y - 6, x + dir * 4, y - 12, bone); q.poly([[x + dir * 2, y + 1], [x + dir * 7, y - 7], [x + dir * 4, y + 3]], lit(horn, t * 0.85)) }
    const sash = (q: Pixels, x: number, half: number) => { q.poly([[x - half, top + 11], [x + half, top + 11], [x + half + 1, top + 18], [x + 2, top + 22], [x - half - 1, top + 18]], gold); q.line(x - half + 1, top + 12, x + half - 3, top + 17, lit(gold, 0.55)); q.line(x + half - 2, top + 12, x - half + 2, top + 17, lit(gold, 0.55)); q.rect(x - 1, top + 13, 2, 3, bone); q.line(x - half, top + 11, x + half - 1, top + 11, bone) }
    if (side) {
      wing(p, cx - 1, top + 3, 1, 21, 27, 0.7); train(p, cx - 1, -4)
      before(p, q => { limb(q, [[cx + 3, top + 4], [cx + 10, top + 10], [cx + 16, top + 5 - s]], 4.6, lit(skin, 0.82), 3); claws(q, [cx + 17, top + 4 - s], [[-3, -7], [2, -9], [6, -6], [7, 0]], 0.92) })
      before(p, q => { q.poly([[cx - 6, top + 1], [cx + 3, top], [cx + 8, top + 5], [cx + 6, top + 10], [cx + 5, top + 14], [cx - 5, top + 14], [cx - 7, top + 6]], slab(skin, cx - 6, 14)); q.line(cx + 2, top + 8, cx + 7, top + 7, dim); sash(q, cx, 5) })
      const hx = cx + 3, hy = top - 7
      before(p, q => {
        crown(q, hx + 2, hy - 6, 1, 0.85); q.poly([[hx - 5, hy - 5], [hx + 1, hy - 8], [hx + 6, hy - 4], [hx + 7, hy], [hx + 9, hy + 2], [hx + 7, hy + 4], [hx + 7, hy + 7], [hx + 3, hy + 8], [hx - 3, hy + 5]], skin); q.rect(hx - 4, hy - 4, 3, 8, dim); q.poly([[hx - 1, hy + 1], [hx - 7, hy - 4], [hx - 2, hy - 2]], skin); q.line(hx + 2, hy - 4, hx + 6, hy - 2, INK); q.rect(hx + 3, hy - 2, 3, 2, hex('#ffb52e')); q.rect(hx + 5, hy - 2, 1, 2, INK); q.line(hx + 2, hy + 3, hx + 6, hy + 5, INK); q.rect(hx + 4, hy + 5, 3, 1, hex('#ff9a3c')); q.poly([[hx + 3, hy + 7], [hx + 7, hy + 7], [hx + 6, hy + 11]], dim)
      })
      before(p, q => crown(q, hx - 3, hy - 5, -1, 1)); before(p, q => wing(q, cx - 4, top + 3, -1, 39, 33, 1))
      before(p, q => { limb(q, [[cx - 2, top + 3], [cx - 9, top - 5 + s * 0.5], [cx - 3, top - 9]], 4.8, skin, 3.4); q.ellipse(cx - 2, top - 9, 2.4, 2.4, skin); q.line(cx - 9, top - 5, cx - 12, top - 7, dim, 2) }); return
    }
    const wings = () => { wing(p, X(6), top + 4, e, 40, 26, back ? 1 : 0.9); wing(p, X(-6), top + 4, -e, 30, 37, back ? 0.9 : 1) }
    const lazy = (q: Pixels) => { limb(q, [[X(-7), top + 4], [X(-15), top - 5 + s * 0.6], [X(-6), top - 10]], 5, skin, 3.6); q.line(X(-15), top - 4, X(-18), top - 6, dim, 2) }, clawed = (q: Pixels) => { limb(q, [[X(7), top + 4], [X(14), top + 12], [X(20), top + 6 - s]], 5, lit(skin, 0.9), 3.2); q.line(X(14), top + 13, X(15), top + 16, dim, 2); claws(q, [X(20), top + 4 - s], [[e * -5, -5], [e * -1, -9], [e * 4, -8], [e * 8, -3]], 0.95) }
    const hy = top - 7
    if (back) {
      before(p, clawed); train(p, cx, 0); before(p, lazy); p.poly([[cx - 8, top], [cx + 8, top], [cx + 6, top + 18], [cx - 6, top + 18]], slab(skin, cx - 8, 16)); sash(p, cx, 6)
      before(p, q => { crown(q, cx - 4, hy - 5, -1, 1); crown(q, cx + 4, hy - 5, 1, 0.88); q.ellipse(cx, hy, 6.5, 8, ball(skin, cx, hy, 7, 8)); q.rect(cx - 1, hy - 6, 2, 12, dim); q.poly([[cx - 5, hy], [cx - 11, hy - 4], [cx - 5, hy + 3]], skin); q.poly([[cx + 5, hy], [cx + 11, hy - 4], [cx + 5, hy + 3]], dim) })
      before(p, q => { q.ellipse(X(-4), hy + 1, 3, 2.6, skin); q.line(X(-4), hy - 1, X(-1), hy, dim) }); wings(); for (let i = 0; i < 4; i++) { p.rect(cx - 1, top + 2 + i * 4, 2, 2, dim); p.rect(cx, top + 1 + i * 4, 1, 1, horn) }; return
    }
    wings(); train(p, cx, 0); before(p, lazy)
    before(p, q => { q.poly([[cx - 9, top + 2], [cx - 4, top - 1], [cx + 4, top - 1], [cx + 9, top + 2], [cx + 7, top + 9], [cx + 5, top + 14], [cx - 5, top + 14], [cx - 7, top + 9]], slab(skin, cx - 9, 18)); q.line(cx - 6, top + 7, cx - 1, top + 7, dim); q.line(cx + 1, top + 7, cx + 6, top + 7, dim); q.rect(cx, top + 2, 1, 8, dim); sash(q, cx, 6) }); before(p, clawed)
    before(p, q => {
      crown(q, cx - 4, hy - 5, -1, 1); crown(q, cx + 4, hy - 5, 1, 0.9); q.poly([[cx - 5, hy], [cx - 11, hy - 4], [cx - 5, hy + 3]], skin); q.poly([[cx + 5, hy], [cx + 11, hy - 4], [cx + 5, hy + 3]], dim)
      q.poly([[cx - 6, hy - 5], [cx - 3, hy - 8], [cx + 3, hy - 8], [cx + 6, hy - 5], [cx + 6, hy + 2], [cx + 3, hy + 7], [cx, hy + 10], [cx - 3, hy + 7], [cx - 6, hy + 2]], slab(skin, cx - 6, 12)); q.poly([[cx - 2, hy - 8], [cx + 2, hy - 8], [cx, hy - 3]], hex('#8a5c28'))
      for (const u of [-1, 1]) { const x = u < 0 ? cx - 5 : cx + 2; q.rect(x, hy - 1, 3, 2, hex('#ffb52e')); q.rect(x + 1, hy - 1, 1, 2, INK); q.line(cx + u * 6 - 0.5, hy - 4, cx + u * 2 - 0.5, hy - 2, INK) } q.rect(cx - 1, hy + 1, 2, 2, dim)
      // The smirk goes up on one side.
      q.rect(cx - 4, hy + 4, 7, 1, INK); q.rect(cx + 3, hy + 3, 1, 1, INK); q.rect(cx + 4, hy + 2, 1, 1, INK); q.rect(cx - 2, hy + 5, 4, 1, hex('#ff9a3c')); q.rect(cx - 1, hy + 6, 3, 1, hex('#8c3a30')); q.rect(cx + 2, hy + 4, 1, 1, WHITE); q.rect(cx - 2, hy + 4, 1, 1, WHITE)
    })
  } },

  /** An elf as green as a leaf, always half in a crouch: black braids down her back, and arms and shins of dark metal set with sparks of amber, with claws to drag along the ground. */
  glissaSunseeker: { w: 58, h: 50, body: 37, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 26 : 29, foot = 48, s = legs(step), d = sink(step), top = foot - 27 + d, hip = foot - 13 + d, X = (u: number) => cx + e * u
    const skin = hex('#9cc878'), dim = hex('#64934f'), black = hex('#2c2a34'), sheen = hex('#66627a'), amber = hex('#ffc23a'), hide = hex('#7a5638'), strap = hex('#c09458'), moss = hex('#8a6440')
    const metal: Fill = (x, y) => ((x + y * 2 + 300) % 9 < 2 ? sheen : black)
    const claw = (q: Pixels, [x, y]: Pt, tips: Pt[]) => { q.ellipse(x, y, 2.6, 2.4, metal); for (const [u, v] of tips) { bar(q, [x, y], [x + u * 0.6, y + v * 0.6], 2, black, 1.6); q.line(x + u * 0.5, y + v * 0.5, x + u, y + v, sheen) } }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt) => { limb(q, [a, b], 4.4, skin, 3.8); const m: Pt = [a[0] + (b[0] - a[0]) * 0.7, a[1] + (b[1] - a[1]) * 0.7]; limb(q, [m, b, c], 4.4, metal, 3.4); q.poly([[b[0] - 2, b[1]], [b[0] + Math.sign(b[0] - a[0]) * 5, b[1] - 3], [b[0] + 2, b[1] + 2]], black); q.rect(b[0], b[1], 1, 1, amber); q.rect((b[0] + c[0]) / 2, (b[1] + c[1]) / 2, 1, 1, amber) }
    const leg = (q: Pixels, a: Pt, knee: Pt, f: Pt, t: number) => { limb(q, [a, knee], 6.4, lit(skin, t), 5); limb(q, [[a[0] + (knee[0] - a[0]) * 0.8, a[1] + (knee[1] - a[1]) * 0.8], knee, [f[0], f[1] - 2]], 5, metal, 3.6); q.poly([[knee[0] - 2, knee[1]], [knee[0] + (side ? 2 : 0), knee[1] - 5], [knee[0] + 3, knee[1]]], black); q.rect(knee[0], knee[1] + 1, 1, 1, amber); const x = f[0] - (side ? 2 : 3); q.rect(x, f[1] - 1, side ? 7 : 6, 2, metal) }
    // A braid that swings a little after she does.
    const braid = (q: Pixels, x: number, y: number, x1: number, y1: number, i: number) => { const n = Math.ceil(Math.hypot(x1 - x, y1 - y)); for (let k = 0; k <= n; k++) { const t = k / n, c = (k + i * 2) % 5 === 4 ? sheen : i % 2 ? black : lit(black, 0.8); q.rect(Math.round(x + (x1 - x) * t + Math.sin(t * 3) * (side ? -2 : 0) - s * t * t * 1.5), Math.round(y + (y1 - y) * t), t > 0.85 ? 1 : 2, 1, c) } }
    const ear = (q: Pixels, x: number, y: number, dir: number, t: number) => { q.poly([[x, y - 1], [x + dir * 7, y - 5], [x + dir * 1, y + 3]], lit(skin, t)); q.line(x + dir, y, x + dir * 4, y - 3, lit(dim, t)) }
    const hx = side ? cx + 7 : cx, hy = top - 5
    if (side) {
      before(p, q => leg(q, [cx - 2, hip], [cx + 5 - s * 3, hip + 4], [cx + 1 - s * 5, foot - (s < 0 ? 2 : 0)], 0.72)); before(p, q => { arm(q, [cx + 4, top + 4], [cx + 11, top + 9], [cx + 17, top + 5 + s]); claw(q, [cx + 18, top + 4 + s], [[3, -6], [6, -4], [7, 0], [4, 3]]) })
      before(p, q => { q.poly([[cx + 1, top + 1], [cx + 7, top + 3], [cx + 7, top + 9], [cx + 3, hip + 2], [cx - 6, hip + 2], [cx - 6, top + 9]], hide); q.poly([[cx + 1, top], [cx + 7, top + 1], [cx + 7, top + 4], [cx, top + 4]], skin); q.line(cx - 4, top + 10, cx + 5, top + 12, strap); q.poly([[cx - 7, hip - 1], [cx + 4, hip], [cx + 3, hip + 4], [cx - 8, hip + 4]], moss) })
      before(p, q => leg(q, [cx - 3, hip], [cx + 5 + s * 3, hip + 3], [cx - 1 + s * 5, foot - (s > 0 ? 2 : 0)], 1)); before(p, q => { q.poly([[cx - 7, hip - 3], [cx + 3, hip - 3], [cx + 5 + s, hip + 2], [cx + 1, hip + 4], [cx - 3, hip + 5], [cx - 9, hip + 4]], moss); q.line(cx - 7, hip - 3, cx + 2, hip - 3, strap) })
      before(p, q => {
        q.poly([[hx - 5, hy - 5], [hx + 2, hy - 7], [hx + 5, hy - 4], [hx + 6, hy], [hx + 8, hy + 2], [hx + 6, hy + 3], [hx + 5, hy + 6], [hx, hy + 7], [hx - 4, hy + 4]], skin); q.rect(hx + 2, hy - 1, 3, 2, WHITE); q.rect(hx + 4, hy - 1, 1, 2, INK); q.line(hx + 1, hy - 3, hx + 4, hy - 3, INK); q.line(hx + 4, hy + 4, hx + 6, hy + 4, hex('#3c5c3a')); q.rect(hx + 4, hy - 5, 1, 1, amber)
        q.poly([[hx + 4, hy - 5], [hx + 1, hy - 9], [hx - 5, hy - 8], [hx - 9, hy - 3], [hx - 8, hy + 5], [hx - 3, hy + 5], [hx - 1, hy - 3]], metal)
      })
      before(p, q => { for (let i = 0; i < 6; i++) braid(q, hx - 2 - i, hy - 5 + i, cx - 5 - i * 1.3, foot - 9 - i * 2.2, i) }); before(p, q => ear(q, hx - 1, hy, -1, 1))
      before(p, q => { arm(q, [cx + 1, top + 4], [cx + 3 - s, top + 12], [cx + 9 - s * 3, top + 18]); claw(q, [cx + 10 - s * 3, top + 19], [[1, 6], [4, 6], [7, 4], [6, 0]]) }); return
    }
    const mane = (q: Pixels) => { for (let i = 0; i < 9; i++) { const u = i - 4; braid(q, cx + u * 1.4 - 1, hy - 6 + Math.abs(u) * 0.8, cx + u * 2.5 - 1, foot - 11 - Math.abs(u) * 2, i) } }
    if (!back) mane(p)
    for (const u of [-1, 1]) { const m = u * s; before(p, q => leg(q, [cx + u * 3, hip], [cx + u * 9, hip + 3 - (m > 0 ? 1 : 0)], [cx + u * 7, foot - (m > 0 ? 3 : 0)], u < 0 ? 1 : 0.82)) }
    const reach = (q: Pixels) => { arm(q, [X(6), top + 4], [X(13), top + 10], [X(17), top + 16 - s]); claw(q, [X(17.5), top + 17 - s], [[e * -2, 6], [e * 1, 8], [e * 4, 7], [e * 6, 4]]) }, guard = (q: Pixels) => { arm(q, [X(-6), top + 4], [X(-12), top + 12], [X(-5), top + 11 + s]); claw(q, [X(-4), top + 10 + s], back ? [] : [[2, -5], [6, -5], [8, -2], [7, 2]]) }
    if (back) { before(p, reach); before(p, guard) }
    before(p, q => { q.poly([[cx - 7, top + 2], [cx + 7, top + 2], [cx + 5, top + 9], [cx + 7, hip + 2], [cx + 2, hip + 5], [cx - 2, hip + 5], [cx - 7, hip + 2], [cx - 5, top + 9]], slab(hide, cx - 7, 14)); q.poly([[cx - 7, top + 3], [cx - 3, top], [cx + 3, top], [cx + 7, top + 3], [cx + 5, top + 4], [cx - 5, top + 4]], skin); q.line(cx - 2, top + 7, cx + 1, top + 11, strap); q.line(cx + 1, top + 7, cx - 2, top + 11, strap); q.poly([[cx - 7, hip - 1], [cx + 7, hip - 1], [cx + 6, hip + 3], [cx, hip + 6], [cx - 6, hip + 3]], moss); q.rect(cx - 7, hip - 2, 14, 1, strap) })
    if (back) { before(p, q => { ear(q, cx - 5, hy, -1, 1); ear(q, cx + 5, hy, 1, 0.82); q.ellipse(cx, hy - 1, 7, 7.4, metal); mane(q) }); return }
    before(p, guard); before(p, reach)
    before(p, q => {
      ear(q, cx - 5, hy, -1, 1); ear(q, cx + 5, hy, 1, 0.82); q.poly([[cx - 6, hy - 5], [cx + 6, hy - 5], [cx + 6, hy + 2], [cx + 3, hy + 6], [cx, hy + 7], [cx - 3, hy + 6], [cx - 6, hy + 2]], slab(skin, cx - 6, 12)); q.poly([[cx - 7, hy - 1], [cx - 6, hy - 6], [cx - 2, hy - 9], [cx + 3, hy - 9], [cx + 7, hy - 5], [cx + 7, hy - 1], [cx + 4, hy - 4], [cx, hy - 6], [cx - 4, hy - 4]], metal)
      for (const u of [-1, 1]) { const x = u < 0 ? cx - 5 : cx + 2; q.rect(x, hy, 3, 2, WHITE); q.rect(u < 0 ? x + 1 : x + 1, hy, 1, 2, INK); q.line(cx + u * 5 - 0.5, hy - 2, cx + u * 2 - 0.5, hy - 1, INK) } q.rect(cx - 1, hy - 4, 2, 1, amber); q.rect(cx - 1, hy + 4, 3, 1, hex('#3c5c3a'))
    })
  } },

  /** Made and not born: platinum from the crest of her helm down to where she ends in a point, wings that go from white to night, a gem in everything, and a shield as long as she is. */
  platinumAngel: { w: 104, h: 82, body: 42, flies: true, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 52, s = legs(step), up = [0, 4, 1, -4][step % 4], d = [0, 1, 2, 1][step % 4], top = 30 + d, X = (u: number) => cx + e * u
    const wing = (q: Pixels, x: number, y: number, dir: number, k: number, tone: number) => {
      const arm = (t: number): Pt => [x + dir * k * 31 * t, y - Math.sin(Math.min(1, t * 1.5) * 1.57) * 15 + Math.max(0, t - 0.62) * 24 - up * t], n = 9
      for (let i = n; i >= 0; i--) { const t = i / n, a = arm(t), b: Pt = [x + dir * k * (4 + 39 * t ** 0.9), Math.min(79, y + 13 + 31 * t ** 1.6 - up * t * 1.4)], l = Math.hypot(b[0] - a[0], b[1] - a[1]); bar(q, a, b, 5.4, (u, v) => lit(plate((Math.hypot(u - a[0], v - a[1]) / l) * (0.62 + t * 0.42) + (i % 2 ? 0.07 : 0)), tone), 2); q.line(a[0] + dir * 2, a[1] + 6, b[0] + dir, b[1] - 2, lit(PLATINUM[t > 0.5 ? 5 : 4], tone)) }
      for (let i = n; i >= 0; i--) { const t = i / n, a = arm(t), l = 9 + t * 7; bar(q, a, [a[0] + dir * 2 * t, a[1] + l], 4.6, (_, v) => lit(PLATINUM[v > a[1] + l - 2 ? 3 : v > a[1] + l - 4 ? 2 : i % 2 ? 1 : 0], tone), 2.4) }
      limb(q, [0, 0.2, 0.42, 0.65, 0.85, 1].map(arm), 5, lit(PLATINUM[1], tone), 2.4); for (let i = 1; i < 20; i++) { const a = arm(i / 20); q.rect(a[0], a[1] - 2, 1, 1, lit(WHITE, tone)) }
    }
    const metal = (x: number, y: number): RGB => plate((y - top - 14) / 36 + ((x + y * 2 + 300) % 9 < 2 ? 0.14 : 0) + (x > cx + 3 ? 0.13 : 0))
    // One leg before the other, feathered with plates, each down to a point.
    const limbs = (q: Pixels, x: number) => {
      const y = top + 17; q.poly([[x + e, y], [x + e * 6, y + 1], [x + e * 7, y + 11], [x + e * 5 + s, y + 24], [x + e * 4 + s * 2, y + 26], [x + e * 2, y + 12]], (a, b) => lit(metal(a, b), 0.84))
      q.poly([[x - 6, y], [x + 5, y], [x + 4, y + 8], [x + 6, y + 10], [x + 3, y + 13], [x + 4, y + 17], [x + 2, y + 19], [x + 2, y + 23], [x - s, y + 33 - d], [x - 3, y + 22], [x - 5, y + 20], [x - 4, y + 16], [x - 7, y + 13], [x - 5, y + 10]], metal)
    }
    const shield = (q: Pixels, x: number, y: number, half: number, face: boolean) => { q.poly([[x - half * 0.7, y - 15], [x, y - 18], [x + half * 0.7, y - 15], [x + half, y - 8], [x + half * 0.85, y + 6], [x + half * 0.5, y + 24], [x + half * 0.3, y + 20], [x, y + 16], [x - half * 0.3, y + 20], [x - half * 0.5, y + 24], [x - half * 0.85, y + 6], [x - half, y - 8]], (a, b) => plate((b - y + 6) / 32 + (a > x + half * 0.45 ? 0.15 : 0) + ((a * 2 + b + 300) % 13 < 1 ? 0.12 : 0))); if (face) gem(q, x, y - 6, Math.max(1.2, half * 0.36), 7); else { q.line(x - half * 0.4, y - 4, x + half * 0.4, y - 4, PLATINUM[4], 2); q.rect(x - 1, y - 14, 1, 26, PLATINUM[3]) } }
    const sword = (q: Pixels, [x, y]: Pt, dir: number) => { const m: Pt = [x + dir * 17, y + 15]; bar(q, [x, y], m, 3.6, WHITE, 3); bar(q, [x, y + 1.2], [m[0], m[1] + 1], 1.2, hex('#a8b4c0')); q.poly([[m[0] - 1.6, m[1] + 1.4], [m[0] + dir * 3, m[1] + 3], [m[0] + 1.6, m[1] - 1.4]], WHITE); bar(q, [x + dir * 4, y - 2], [x - dir * 1, y + 5], 2.4, GOLD); q.ellipse(x - dir, y - 1, 2.6, 2.6, PLATINUM[2]) }
    const torso = (q: Pixels, x: number, n: number) => { q.poly([[x - 8 * n, top + 2], [x - 3 * n, top - 1], [x + 3 * n, top - 1], [x + 8 * n, top + 2], [x + 6 * n, top + 8], [x + 4 * n, top + 12], [x + 6 * n, top + 18], [x - 6 * n, top + 18], [x - 4 * n, top + 12], [x - 6 * n, top + 8]], slab(PLATINUM[1], x - 7 * n, 14 * n)); for (const v of [10, 12, 14]) q.line(x - 3 * n, top + v, x + 3 * n - 1, top + v, PLATINUM[3]) }
    const hy = top - 7
    if (side) {
      before(p, q => wing(q, cx - 2, top + 3, -1, 0.72, 0.72)); limbs(p, cx)
      before(p, q => { sword(q, [cx + 14, top + 9 + s * 0.6], 1); limb(q, [[cx + 3, top + 4], [cx + 8, top + 10], [cx + 13, top + 9 + s * 0.6]], 4.4, PLATINUM[2], 3) }); before(p, q => torso(q, cx, 0.75)); gem(p, cx + 4, top + 5, 1, 2)
      before(p, q => {
        q.line(cx - 3, top, cx - 10, top + 3, PLATINUM[3]); q.poly([[cx - 4, hy - 4], [cx + 5, hy - 4], [cx + 6, hy], [cx + 7, hy + 2], [cx + 5, hy + 3], [cx + 5, hy + 6], [cx, hy + 7], [cx - 3, hy + 5]], PLATINUM[1])
        q.poly([[cx + 7, hy - 3], [cx + 5, hy - 8], [cx, hy - 12], [cx - 7, hy - 17], [cx - 6, hy - 10], [cx - 7, hy - 3], [cx - 5, hy + 5], [cx - 1, hy + 5], [cx, hy - 2]], (a, b) => (a < cx - 3 ? PLATINUM[2] : (a + b + 200) % 8 < 1 ? PLATINUM[2] : WHITE)); q.rect(cx + 3, hy, 3, 1, INK); q.rect(cx + 4, hy + 4, 2, 1, PLATINUM[3])
      }); gem(p, cx + 3, hy - 6, 1.2, 2.4)
      before(p, q => wing(q, cx - 4, top + 3, -1, 0.95, 1)); before(p, q => { limb(q, [[cx - 1, top + 4], [cx + 1, top + 11]], 4.6, PLATINUM[1], 4); shield(q, cx + 4, top + 15 - s * 0.6, 4.6, true) }); return
    }
    const guard = (q: Pixels) => { limb(q, [[X(-7), top + 4], [X(-12), top + 10]], 4.6, PLATINUM[1], 4); shield(q, X(-13), top + 15 - s * 0.6, 7, !back) }, armed = (q: Pixels) => { sword(q, [X(16), top + 12 + s * 0.6], e); limb(q, [[X(7), top + 4], [X(12), top + 9], [X(15), top + 12 + s * 0.6]], 4.6, PLATINUM[2], 3) }
    const wings = (q: Pixels) => { wing(q, cx + 5, top + 3, 1, 0.98, 0.9); wing(q, cx - 5, top + 3, -1, 0.98, 1) }
    const helm = (q: Pixels) => q.poly([[cx - 7, hy + 1], [cx - 7, hy - 5], [cx - 4, hy - 10], [cx - 1, hy - 17], [cx + 3, hy - 11], [cx + 7, hy - 5], [cx + 7, hy + 1], [cx + 5, hy + 5], [cx + 4, hy - 1], [cx, hy - 3], [cx - 4, hy - 1], [cx - 5, hy + 5]], (a, b) => (a > cx + 3 ? PLATINUM[2] : (a + b * 2 + 200) % 11 < 1 ? PLATINUM[2] : a < cx - 4 ? PLATINUM[1] : WHITE))
    if (back) { before(p, guard); limbs(p, cx); torso(p, cx, 1); before(p, wings); before(p, armed); before(p, q => { limb(q, [[cx, top + 2], [cx, top + 13]], 4, PLATINUM[2], 2); for (let i = 0; i < 4; i++) q.rect(cx - 1, top + 2 + i * 3, 2, 1, PLATINUM[4]) }); before(p, q => { q.ellipse(cx, hy, 6.6, 7, PLATINUM[1]); helm(q); q.poly([[cx - 6, hy - 4], [cx + 6, hy - 4], [cx + 5, hy + 6], [cx, hy + 9], [cx - 5, hy + 6]], slab(PLATINUM[1], cx - 6, 12)); q.rect(cx - 1, hy - 12, 1, 18, PLATINUM[3]) }); return }
    wings(p); before(p, q => limbs(q, cx)); before(p, q => torso(q, cx, 1)); gem(p, cx, top + 5, 1.6, 3); p.line(cx - 4, top, cx - 12, top - 3, PLATINUM[4]); p.line(cx + 4, top, cx + 12, top - 3, PLATINUM[4])
    before(p, armed); before(p, guard)
    before(p, q => { q.poly([[cx - 5, hy - 4], [cx + 5, hy - 4], [cx + 5, hy + 3], [cx + 2, hy + 7], [cx - 2, hy + 7], [cx - 5, hy + 3]], slab(PLATINUM[1], cx - 5, 10)); helm(q); q.rect(cx - 4, hy + 1, 3, 1, INK); q.rect(cx + 1, hy + 1, 3, 1, INK); q.set(cx - 5, hy, INK); q.set(cx + 4, hy, INK); q.rect(cx - 1, hy + 4, 2, 1, PLATINUM[4]) }); gem(p, cx, hy - 7, 1.6, 3.4)
  }, spark(p, view, step) {
    // A glint that goes from gem to gem.
    const d = [0, 1, 2, 1][step % 4], at: Pt | null = view === 'back' ? null : view === 'side' ? ([[55, 17 + d], [56, 39 + d], null, null] as (Pt | null)[])[step % 4] : ([[51, 16 + d], [38, 39 + d], null, null] as (Pt | null)[])[step % 4]
    if (at) for (const [u, v] of [[0, 0], [1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(at[0] + u, at[1] + v, WHITE)
  } },
} satisfies Record<string, Beast>
