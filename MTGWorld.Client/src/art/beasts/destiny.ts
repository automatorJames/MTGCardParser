import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, type BeastView, FLAME, GOLD, INK, IRON, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Pt = [number, number]

/** A tapering, bending thing through several points, round all along: as thick as asked at each. */
const taper = (p: Pixels, at: [number, number, number][], f: Fill) => at.forEach(([x, y, r], i) => {
  const [u, v, q] = at[i - 1] ?? [x, y, r], n = Math.max(1, Math.ceil(Math.hypot(x - u, y - v)))
  for (let k = 0; k <= n; k++) { const t = k / n; p.ellipse(u + (x - u) * t, v + (y - v) * t, q + (r - q) * t, q + (r - q) * t, f) }
})
/** A bent stroke from one point to another, drawn toward a third. */
const bow = (p: Pixels, a: Pt, by: Pt, b: Pt, wide: number, f: Fill) => {
  const n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1]) * 1.4)
  for (let i = 0; i <= n; i++) { const t = i / n, w = Math.max(1, Math.round(wide * (1 - t * t * 0.7))); p.rect(Math.round((1 - t) ** 2 * a[0] + 2 * t * (1 - t) * by[0] + t * t * b[0]), Math.round((1 - t) ** 2 * a[1] + 2 * t * (1 - t) * by[1] + t * t * b[1]), w, w, f) }
}
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}

/** What a fill comes to at one pixel. */
const shade = (f: Fill, x: number, y: number) => (typeof f === 'function' ? f(x, y) : f)

const RUBY = hex('#e2304a')

/** Where the Negator's joints are that nothing but lightning holds together: elbows and knees. */
const joints = (view: BeastView, step: number): Pt[] => {
  const s = legs(step), d = sink(step)
  return view === 'side' ? [[40 + s * 2, 36 + d], [15 - s * 2, 33 + d], [33 + s * 4, 43], [17 - s * 4, 44]] : [[13, 31 + d + s], [56, 31 + d - s], [25, 46 - (s > 0 ? 1 : 0)], [44, 46 - (s < 0 ? 1 : 0)]]
}

/** Urza's Destiny. */
export const DESTINY = {
  /** A blue lion with a scorpion's tail and a great golden mane, a steel spike on its chin and drool on its teeth. */
  masticore: { w: 70, h: 60, body: 33, paint(p, view, step) {
    const cx = 35, foot = 58, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const hide = hex('#7672c8'), dim = hex('#4b4790'), lime = hex('#b9dc86'), gold = hex('#dda32c'), deep = hex('#94601c'), pale = hex('#fbdc6c'), bulb = hex('#c98a2e'), gum = hex('#5a1c34')
    const strand = (q: Pixels, x: number, y: number, a: number, r: number, i: number, droop = 0) => { const c = Math.cos(a), n = Math.sin(a), f = i % 3 === 0 ? pale : i % 3 === 1 ? gold : deep; bow(q, [x + c * 5, y + n * 5], [x + c * r * 0.7, y + n * r * 0.7], [x + c * r, y + n * r + droop], 4, f) }
    const tail = (q: Pixels, at: [number, number, number][], sting: [Pt, Pt]) => {
      at.forEach(([x, y, r]) => { q.ellipse(x, y, r + 0.6, r + 0.6, dim); orb(q, x, y, r, r, hide); q.rect(x - r * 0.5, y - r * 0.6, 2, 1, lime) })
      const [x, y] = at[at.length - 1], [by, tip] = sting, bx = (x + by[0]) / 2, b = (y + by[1]) / 2
      bow(q, [bx, b], by, tip, 4, deep); orb(q, bx, b, 4.4, 4, bulb); q.rect(bx - 2, b - 3, 2, 2, pale); bow(q, [bx + (tip[0] > bx ? 2 : -3), b], by, tip, 3, pale)
    }
    const paw = (q: Pixels, x: number, y: number, tone: number, wide: number) => { q.ellipse(x, y - 1.5, wide, 3, ball(lit(hide, tone), x, y - 1, wide, 3)); for (let i = 0; i < 3; i++) { const u = x + (side ? 0 : -wide + 1) + i * (side ? 2.4 : wide - 1); q.rect(u, y - 1, 2, 2, lit(pale, tone)); q.set(u + 1, y + 1, lit(gold, tone)) } }
    if (side) {
      tail(p, [[14, 39 + d, 4.4], [9, 33 + d, 4], [7.5 - s * 0.4, 26, 3.7], [8 - s * 0.6, 19, 3.4], [11 - s, 13, 3.1], [17 - s, 9, 2.8]], [[25 - s, 6], [30 - s, 14]])
      const hind = (l: number, tone: number, x: number) => { taper(p, [[x, 41 + d, 5], [x + 3 + l * 2, 47, 3.6], [x - 3 + l * 3, 52, 2.8], [x - 1 + l * 3.5, foot - 2 - (l > 0 ? 1 : 0), 2.4]], lit(hide, tone)); paw(p, x + 1 + l * 3.5, foot - (l > 0 ? 1 : 0), tone, 5) }
      const fore = (l: number, tone: number, x: number) => { const up = l > 0 ? 4 : 0; taper(p, [[x, 38 + d, 4.6], [x + 1 + l * 3, 47 - up, 3.6], [x + 2 + l * 5, foot - 3 - up, 3]], lit(hide, tone)); paw(p, x + 4 + l * 5, foot - up, tone, 5) }
      hind(s, 0.66, 24); fore(-s, 0.66, 48)
      orb(p, 32, 37 + d, 17, 8.5, hide); p.ellipse(32, 42 + d, 11, 3, dim)
      for (let i = 0; i < 4; i++) p.line(25 + i * 4, 35 + d, 24 + i * 4, 41 + d, dim)
      p.line(18, 31 + d, 32, 29 + d, lime)
      before(p, q => { orb(q, 18, 40 + d, 8.6, 8.4, hide); taper(q, [[18, 43 + d, 6], [20 - s * 2, 48, 3.8], [14 - s * 3, 53, 2.8], [16 - s * 3.5, foot - 2 - (s < 0 ? 1 : 0), 2.4]], hide); paw(q, 18 - s * 3.5, foot - (s < 0 ? 1 : 0), 1, 5) })
      p.rect(12, 34 + d, 6, 1, lime); p.line(16, 45 + d, 23, 43 + d, dim)
      before(p, q => { orb(q, 41, 37 + d, 7, 8, hide); const up = s > 0 ? 4 : 0; taper(q, [[41, 40 + d, 5.4], [42 + s * 3, 48 - up, 4], [43 + s * 5, foot - 3 - up, 3.2]], hide); paw(q, 45 + s * 5, foot - up, 1, 5.4) })
      const hx = 52, hy = 24 + d
      before(p, q => {
        // The mane sweeps back and down from the face.
        for (let i = 0; i < 24; i++) strand(q, hx - 5, hy + 2, (292 - i * 9.6 + s * 2) * Math.PI / 180, 18.5 + 2 * Math.sin(i * 1.9), i, i > 8 ? 2 : 0)
        for (let i = 0; i < 20; i++) strand(q, hx - 4, hy + 2, (286 - i * 11.6) * Math.PI / 180, 13 + 1.5 * Math.sin(i * 2.3), i + 1, 1)
      })
      before(p, q => { orb(q, hx - 4, hy - 6, 2.6, 2.6, hide); orb(q, hx + 1, hy - 1, 6, 6.8, hide); q.poly([[hx, hy - 6], [hx + 6, hy - 6], [hx + 11, hy - 3], [hx + 12, hy + 1], [hx + 9, hy + 3], [hx, hy + 4]], hide); q.poly([[hx - 3, hy + 3], [hx + 2, hy + 6], [hx + 10, hy + 6 + d], [hx + 10, hy + 9 + d], [hx + 4, hy + 11 + d], [hx - 3, hy + 8]], lit(hide, 0.84)) })
      p.poly([[hx + 1, hy + 2], [hx + 10, hy + 2], [hx + 9, hy + 7 + d], [hx + 3, hy + 6 + d]], gum); for (let i = 0; i < 4; i++) { p.rect(hx + 2 + i * 2, hy + 2, 1, 2, WHITE); if (i) p.rect(hx + 2 + i * 2, hy + 5 + d, 1, 2, WHITE) }
      p.rect(hx + 10, hy - 4, 3, 2, dim); p.line(hx + 6, hy - 2, hx + 9, hy, dim); p.rect(hx + 3, hy - 4, 3, 3, INK); p.rect(hx + 4, hy - 3, 2, 2, hex('#fff06a')); p.set(hx + 5, hy - 2, INK); p.line(hx, hy - 5, hx + 6, hy - 6, dim, 2)
      p.line(hx + 5, hy + 10 + d, hx + 8, hy + 18 + d, STEEL, 2); p.line(hx + 7, hy + 11 + d, hx + 9, hy + 18 + d, IRON)
      return
    }
    const haunch = (q: Pixels, e: number, tone: number) => { const l = e * s > 0 ? 2 : 0; orb(q, cx + e * 9, 43 + d, 7.4, 9, lit(hide, tone)); paw(q, cx + e * 12, foot - l, tone, 5) }
    if (back) {
      for (const e of [-1, 1]) { const l = e * s < 0 ? 1 : 0; paw(p, cx + e * 15, foot - 2 - l, 0.66, 4) }
      for (let i = 0; i < 25; i++) strand(p, cx, 25 + d, (198 + i * 6 + s) * Math.PI / 180, 16 + 2.4 * Math.sin(i * 1.7), i)
      for (let i = 0; i < 25; i++) strand(p, cx, 26 + d, (150 + i * 10) * Math.PI / 180, 11 + 1.5 * Math.sin(i * 2.7), i + 1)
      for (const e of [-1, 1]) before(p, q => orb(q, cx + e * 7, 14 + d, 2.6, 2.2, lit(hide, e < 0 ? 0.9 : 0.75)))
      before(p, q => { orb(q, cx, 38 + d, 13, 11, hide) }); p.line(cx, 28 + d, cx, 36 + d, dim, 2); for (const e of [-1, 1]) p.line(cx + e * 4, 31 + d, cx + e * 8, 33 + d, lime)
      before(p, q => { haunch(q, -1, 1); haunch(q, 1, 0.8) })
      before(p, q => tail(q, [[cx - 1, 43 + d, 4.4], [cx - 9, 42 + d, 4.2], [cx - 17, 39 + d, 4], [cx - 23, 33 + d, 3.7], [cx - 25 + s, 25, 3.4], [cx - 24 + s, 18, 3.1], [cx - 20 + s, 11, 2.8]], [[cx - 13 + s, 2], [cx - 8 + s, 12]]))
      return
    }
    haunch(p, -1, 0.7); haunch(p, 1, 0.6)
    tail(p, [[cx + 15, 44 + d, 4.4], [cx + 21, 39 + d, 4], [cx + 25, 32, 3.7], [cx + 26 + s, 25, 3.4], [cx + 25 + s, 18, 3.1], [cx + 21 + s, 11, 2.8]], [[cx + 14 + s, 2], [cx + 9 + s, 12]])
    for (const e of [-1, 1]) before(p, q => { const l = e * s > 0 ? 4 : 0, f = lit(hide, e < 0 ? 1 : 0.8); taper(q, [[cx + e * 8, 40 + d, 6], [cx + e * 10, 48 - l, 4.4], [cx + e * 10, foot - 3 - l, 3.4]], f); paw(q, cx + e * 10, foot - l, e < 0 ? 1 : 0.8, 5.6) })
    const hy = 30 + d
    before(p, q => {
      for (let i = 0; i < 36; i++) strand(q, cx, hy, (i * 10 + s * 2) * Math.PI / 180, 17 + 2.4 * Math.sin(i * 1.9), i, i < 18 ? 1.5 : 0)
      for (let i = 0; i < 30; i++) strand(q, cx, hy, (i * 12 + 5) * Math.PI / 180, 12 + 1.4 * Math.sin(i * 2.3), i + 1, 0)
    })
    before(p, q => { for (const e of [-1, 1]) orb(q, cx + e * 8, hy - 8, 2.8, 2.8, lit(hide, e < 0 ? 1 : 0.8)); orb(q, cx, hy - 1, 9, 8, hide); q.poly([[cx - 8, hy + 1], [cx + 8, hy + 1], [cx + 6, hy + 10 + d], [cx - 6, hy + 10 + d]], slab(hide, cx - 8, 16)) })
    p.poly([[cx - 6, hy + 3], [cx + 6, hy + 3], [cx + 5, hy + 8 + d], [cx - 5, hy + 8 + d]], gum); for (const u of [-6, -4, -1, 1, 4]) p.rect(cx + u, hy + 3, 1, 2, WHITE); for (const u of [-5, 4]) p.rect(cx + u, hy + 5 + d, 1, 3, WHITE); for (const u of [-3, 0, 2]) p.rect(cx + u, hy + 7 + d, 1, 1, WHITE)
    p.poly([[cx - 3, hy - 1], [cx + 3, hy - 1], [cx + 1, hy + 2], [cx - 1, hy + 2]], dim); p.rect(cx - 1, hy - 5, 2, 4, lit(hide, 1.25))
    for (const e of [-1, 1]) { const x = e < 0 ? cx - 6 : cx + 3; p.rect(x, hy - 4, 3, 3, INK); p.rect(x, hy - 3, 2 + (e > 0 ? 1 : 0), 2, hex('#fff06a')); p.set(e < 0 ? x + 1 : x + 1, hy - 2, INK); p.line(cx + e * 7 - (e > 0 ? 1 : 0), hy - 6, cx + e * 2, hy - 4, dim, 1) }
    p.poly([[cx - 2, hy + 10 + d], [cx + 2, hy + 10 + d], [cx, hy + 19 + d]], (x) => (x < cx ? STEEL : IRON))
  }, spark(p, view, step) {
    // It has not eaten since breakfast.
    if (view === 'back') return
    const drop = hex('#d6f0ff'), d = sink(step)
    if (view === 'side') p.rect(62, 31 + d + step, 1, 2, drop); else p.rect(30, 39 + d + step, 1, 2, drop)
  } },

  /** An old scholar in a white and blue robe, silver braids and a knowing smile, who holds up a pair of gold spectacles and carries the library along behind. */
  academyRector: { w: 56, h: 62, body: 42, paint(p, view, step) {
    const cx = 28, foot = 60, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const skin = hex('#cf8f68'), grey = hex('#b9bfca'), ash = hex('#8088a0'), robe = hex('#e9eef8'), blue = hex('#3f7fd0'), navy = hex('#2a5196'), page = hex('#fff4d8'), hide = hex('#9a5a34')
    const covers = ['#a8432f', '#3c7a55', '#d09a35', '#6b4a92', '#2f6d8c', '#b86a34'].map(hex)
    const tower = (q: Pixels, x: number, y: number, full: number) => { let v = y; for (let i = 0; i < 6; i++) { const h = [5, 4, 5, 3, 5, 4][i], w = [16, 14, 15, 12, 14, 10][i] * full, sway = Math.round([0, 0, 0.5, 1, 1.4, 2][i] * s + [0, 1, -1, 1, 0, -1][i]); v -= h; const l = Math.round(x - w / 2 + sway); q.rect(l, v, w, h, covers[i]); q.rect(l, v, w, 1, lit(covers[i], 1.3)); if (full < 1) { q.rect(l + 1, v + 1, w - 2, h - 2, page); q.rect(l + 1, v + 2, w - 2, 1, hex('#d8c49a')); q.rect(l + w - 1, v, 1, h, covers[i]) } else { q.rect(l + 2, v, 2, h, lit(covers[i], 0.65)); q.rect(l + w - 4, v, 2, h, lit(covers[i], 0.65)); if (h > 4) q.rect(l + 6, v + 2, w - 12, 1, GOLD) } } }
    const specs = (q: Pixels, x: number, y: number, two: boolean) => { for (const u of two ? [0, 7] : [0]) { q.rect(x + u + 1, y, 4, 6, GOLD); q.rect(x + u, y + 1, 6, 4, GOLD); q.rect(x + u + 1, y + 1, 4, 4, hex('#a9d4f4')); q.line(x + u + 1, y + 3, x + u + 3, y + 1, WHITE) } if (two) q.rect(x + 6, y + 2, 1, 1, GOLD); q.line(x, y + 3, x - 1, y + 7, lit(GOLD, 0.8)); if (two) q.line(x + 12, y + 3, x + 13, y + 7, lit(GOLD, 0.8)) }
    const top = 28 + d
    if (side) {
      const x = cx + 3
      tower(p, x - 11, 47 + d, 0.8); p.rect(x - 19, 47 + d, 14, 2, hide)
      p.rect(x - 4 - s * 3, foot - 2, 6, 2, hide); p.rect(x - 1 + s * 3, foot - 2 - (s ? 1 : 0), 6, 2, hide)
      p.poly([[x - 5, top + 12], [x + 5, top + 12], [x + 8 + Math.max(0, s * 2), foot - 2], [x - 7 - d, foot - 2]], (u, v) => (v > foot - 5 ? (v === foot - 5 + 1 ? navy : blue) : shade(slab(robe, x - 7, 15), u, v)))
      p.poly([[x - 5, top + 1], [x + 3, top], [x + 6, top + 6], [x + 5, top + 14], [x - 5, top + 14]], slab(robe, x - 6, 13)); p.rect(x + 3, top + 2, 2, 12, blue); p.rect(x + 4, top + 14, 2, 14, blue); for (let i = 0; i < 4; i++) p.rect(x + 1, top + 16 + i * 4, 3, 1, blue)
      p.line(x - 6, top + 4, x + 2, top, hide, 2); p.rect(x - 3, top - 2, 7, 3, blue); p.rect(x - 3, top - 2, 7, 1, lit(blue, 1.3))
      before(p, q => { taper(q, [[x + 2, top + 5, 3], [x + 5, top + 11, 3]], robe); q.poly([[x + 2, top + 10], [x + 9, top + 9], [x + 9, top + 14], [x + 2, top + 17]], robe); q.rect(x + 8, top + 9, 2, 5, blue); q.rect(x + 10, top + 10, 3, 3, skin) })
      before(p, q => { q.poly([[x + 9, top + 12], [x + 18, top + 8], [x + 19, top + 10], [x + 10, top + 15]], hide); q.poly([[x + 9, top + 11], [x + 17, top + 6], [x + 18, top + 8], [x + 10, top + 13]], page) })
      const hx = x + 1, hy = 20 + d
      before(p, q => { q.poly([[hx - 5, hy - 6], [hx + 4, hy - 7], [hx + 6, hy - 2], [hx + 8, hy + 1], [hx + 6, hy + 3], [hx + 5, hy + 6], [hx - 2, hy + 7], [hx - 5, hy + 4]], skin); q.poly([[hx - 6, hy - 6], [hx - 2, hy - 9], [hx + 4, hy - 8], [hx + 5, hy - 5], [hx, hy - 4], [hx - 1, hy + 3], [hx - 5, hy + 5], [hx - 7, hy]], grey) })
      p.line(hx - 4, hy - 7, hx + 2, hy - 8, WHITE); p.line(hx - 5, hy - 3, hx - 2, hy - 5, ash)
      before(p, q => { for (let i = 0; i < 6; i++) q.ellipse(hx - 4 - i * 0.3 - s * i * 0.2, hy + 4 + i * 2.6, 2.1, 1.9, i % 2 ? ash : grey); q.rect(hx - 7 - s, hy + 19, 3, 2, blue) })
      p.rect(hx + 3, hy - 3, 3, 1, grey); p.rect(hx + 4, hy - 1, 1, 2, INK); p.rect(hx + 3, hy + 4, 3, 1, hex('#8a4838')); p.set(hx + 2, hy + 3, hex('#8a4838')); p.rect(hx + 1, hy + 1, 2, 1, hex('#e0a07c'))
      before(p, q => { taper(q, [[x + 1, top + 5, 2.6], [x + 9, top + 5, 2.4]], robe); taper(q, [[x + 10, top + 3, 2.4], [x + 12, top - 1 - s, 2]], robe); q.rect(x + 11, top - 4 - s, 4, 4, skin) }); before(p, q => specs(q, x + 12, top - 11 - s, false))
      return
    }
    if (!back) tower(p, cx, 45 + d, 1.45)
    for (const e of [-1, 1]) p.rect(cx + e * 5 - 3, foot - 2 - (e * s > 0 ? 1 : 0), 6, 2, hide)
    p.poly([[cx - 7, top + 12], [cx + 7, top + 12], [cx + 11 + s, foot - 2], [cx - 11 + s, foot - 2]], (u, v) => (v > foot - 6 ? (v === foot - 5 ? navy : (u + 40) % 5 < 2 && v > foot - 4 ? robe : blue) : shade(slab(robe, cx - 11, 22), u, v)))
    p.line(cx - 5, top + 16, cx - 7 + s, foot - 7, hex('#bac6de')); p.line(cx + 5, top + 16, cx + 7 + s, foot - 7, hex('#a4b0cc'))
    p.poly([[cx - 7, top], [cx + 7, top], [cx + 8, top + 6], [cx + 7, top + 14], [cx - 7, top + 14], [cx - 8, top + 6]], slab(robe, cx - 8, 16))
    if (back) {
      for (const e of [-1, 1]) taper(p, [[cx + e * 8, top + 3, 3], [cx + e * 11, top + 9, 3], [cx + e * 10, top + 14 + e * s, 3]], lit(robe, e < 0 ? 0.96 : 0.8))
      const hy = 19 + d
      before(p, q => { q.rect(cx - 5, hy + 7, 10, 3, blue); orb(q, cx, hy, 8, 9, grey) }); p.line(cx, hy - 8, cx, hy + 6, ash)
      for (const e of [-1, 1]) before(p, q => { for (let i = 0; i < 6; i++) q.ellipse(cx + e * (7 + i * 0.5), hy + 4 + i * 2.7, 2.2, 2, i % 2 ? ash : grey) })
      before(p, q => { tower(q, cx, top + 21, 1); q.rect(cx - 9, top + 21, 18, 2, hide) })
      before(p, q => { for (const e of [-1, 1]) q.line(cx + e * 5 - 1, top + 22, cx + e * 4 + s * 0.6 - 1, top - 4, hide, 2); q.rect(cx - 1, top + 8, 3, 3, GOLD) })
      before(p, q => { q.rect(cx + 9, top - 3 - s, 4, 4, skin); taper(q, [[cx + 11, top + 7, 2.8], [cx + 11, top + 2 - s, 2.4]], lit(robe, 0.86)) }); before(p, q => specs(q, cx + 9, top - 10 - s, true))
      return
    }
    // The knotwork down the front of the robe.
    for (const e of [-1, 1]) { p.line(cx + e * 2 - (e > 0 ? 1 : 0), top + 3, cx + e * 3 - (e > 0 ? 1 : 0), foot - 7, blue); for (const v of [5, 18, 24]) { p.rect(cx + e * 5 - (e > 0 ? 2 : 1), top + v, 3, 1, blue); p.rect(cx + e * 5 - (e > 0 ? 2 : 1), top + v + 3, 3, 1, blue); p.rect(cx + e * 6 - (e > 0 ? 1 : 0), top + v, 1, 4, blue) } }
    p.rect(cx - 1, top + 6, 2, 2, navy); p.rect(cx - 1, top + 20, 2, 2, navy); for (const e of [-1, 1]) p.line(cx + e * 7 - 1, top, cx + e * 5 - 1, top + 12, hide, 2)
    p.rect(cx - 5, top - 3, 10, 4, blue); p.rect(cx - 5, top - 3, 10, 1, lit(blue, 1.3)); p.rect(cx - 1, top - 2, 2, 3, navy)
    const hy = 18 + d
    before(p, q => { orb(q, cx, hy - 1, 8.4, 8.4, grey); q.poly([[cx - 6, hy - 4], [cx - 1, hy - 7], [cx + 1, hy - 7], [cx + 6, hy - 4], [cx + 7, hy + 2], [cx + 4, hy + 8], [cx - 4, hy + 8], [cx - 7, hy + 2]], slab(skin, cx - 7, 14)) })
    p.line(cx - 6, hy - 5, cx, hy - 8, WHITE); p.line(cx + 1, hy - 8, cx + 6, hy - 5, ash); p.rect(cx - 5, hy - 3, 3, 1, grey); p.rect(cx + 2, hy - 4, 3, 1, grey)
    p.rect(cx - 4, hy - 1, 2, 2, INK); p.rect(cx + 2, hy - 1, 2, 2, INK); p.set(cx - 4, hy - 1, WHITE); p.set(cx + 2, hy - 1, WHITE); p.rect(cx - 1, hy, 2, 3, lit(skin, 1.22)); p.set(cx - 6, hy, lit(skin, 0.7)); p.set(cx + 5, hy, lit(skin, 0.7))
    p.rect(cx - 2, hy + 5, 4, 1, hex('#8a4838')); p.set(cx + 2, hy + 4, hex('#8a4838')); p.set(cx - 3, hy + 4, hex('#8a4838')); p.rect(cx - 5, hy + 2, 2, 1, hex('#e3a07a')); p.rect(cx + 3, hy + 2, 2, 1, hex('#e3a07a'))
    for (const e of [-1, 1]) before(p, q => { for (let i = 0; i < 6; i++) q.ellipse(cx + e * (8 + i * 0.4) + s * i * 0.15, hy + 4 + i * 2.7, 2.2, 2, i % 2 ? ash : grey); q.rect(cx + e * 10 - 1.5, hy + 19, 3, 2, blue) })
    before(p, q => { taper(q, [[cx + 8, top + 4, 3], [cx + 11, top + 10, 3], [cx + 6, top + 13, 3]], lit(robe, 0.86)); q.rect(cx + 3, top + 10, 2, 6, blue) })
    before(p, q => { q.poly([[cx - 6, top + 9], [cx, top + 11], [cx + 7, top + 9], [cx + 7, top + 16], [cx, top + 18], [cx - 6, top + 16]], hide); q.rect(cx + 1, top + 13, 4, 3, skin) }); p.rect(cx - 6, top + 8, 13, 1, page); p.line(cx - 5, top + 9, cx, top + 10, page); p.line(cx, top + 10, cx + 6, top + 9, page); p.rect(cx - 4, top + 13, 3, 1, GOLD)
    before(p, q => { taper(q, [[cx - 8, top + 4, 3], [cx - 12, top + 9, 2.8]], robe); taper(q, [[cx - 13, top + 7, 2.8], [cx - 14, top + 2 - s, 2.6]], robe); q.rect(cx - 17, top - 1 - s, 6, 2, blue); q.rect(cx - 16, top - 5 - s, 4, 4, skin) }); before(p, q => specs(q, cx - 21, top - 12 - s, true))
  } },

  /** A magpie as big as a man, with a stolen crown over one eye, a ruby in its beak and somebody's spoon under its wing. */
  thievingMagpie: { w: 72, h: 52, body: 36, paint(p, view, step) {
    const cx = 36, foot = 50, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const black = hex('#2c2a3c'), gloss = hex('#35609a'), teal = hex('#2f8a86'), white = hex('#f4f6fb'), shade = hex('#b9c2d8'), beak = hex('#3c3a48'), shank = hex('#4a4656')
    const foe = (q: Pixels, x: number, y: number) => { q.rect(x - 2, y, 8, 1, shank); q.rect(x - 4, y, 2, 1, shank); q.rect(x + 2, y - 1, 2, 1, shank); q.set(x + 6, y, INK) }
    const crown = (q: Pixels, x: number, y: number, w: number, lean: number) => { for (let i = 0; i < w; i++) { const v = Math.round(y + i * lean); q.rect(x + i, v - 3, 1, 3, i === Math.floor(w / 2) ? GOLD : i < w / 2 ? hex('#ffd85a') : GOLD); if (i % 3 === 0) q.rect(x + i, v - 6, 1, 3, hex('#ffe58a')) } q.rect(x + Math.floor(w / 2), Math.round(y + w / 2 * lean) - 2, 1, 1, RUBY) }
    const jewel = (q: Pixels, x: number, y: number) => { const u = x - s; q.rect(x - 1, y, 3, 1, GOLD); q.rect(x - 2, y + 1, 1, 2, GOLD); q.rect(x + 2, y + 1, 1, 2, GOLD); q.rect(u - 1, y + 3, 3, 1, GOLD); orb(q, u + 0.5, y + 6, 3, 2.8, RUBY); q.rect(u - 1, y + 4, 2, 1, WHITE) }
    const spoon = (q: Pixels, x: number, y: number, dx: number) => { q.line(x, y, x + dx, y - 7, STEEL, 1); q.line(x + 1, y, x + dx + 1, y - 7, IRON, 1); q.ellipse(x + dx + 1, y - 9, 2.4, 3, STEEL); q.set(x + dx, y - 10, WHITE) }
    if (side) {
      const y = 28 + d
      const leg = (l: number, x: number, tone: number) => { const up = l > 0 ? 3 : 0; p.line(x, y + 7, x - 1 + l * 2, y + 14 - up, lit(shank, tone), 2); p.line(x - 1 + l * 2, y + 14 - up, x + 1 + l * 5, foot - 1 - up, lit(shank, tone), 2); foe(p, x + 1 + l * 5, foot - up); return [x + l * 3, foot - 5 - up] }
      leg(-s, 40, 0.75)
      const wag = -d * 3
      p.poly([[27, y - 3], [27, y + 4], [6, y + 5 + wag], [2, y + 3 + wag], [3, y + 1 + wag]], (u, v) => (v - y - wag * (1 - u / 30) < (30 - u) * 0.09 - 0.5 ? gloss : black)); p.line(5, y + 2 + wag, 26, y - 1, teal); p.line(12, y + 4 + wag * 0.7, 26, y + 2, lit(black, 1.3))
      const [ax, ay] = leg(s, 35, 1.15); p.rect(ax - 1, ay, 4, 1, GOLD)
      p.poly([[24, y - 4], [34, y - 8], [46, y - 9], [51, y - 2], [48, y + 5], [40, y + 9], [31, y + 8], [25, y + 3]], ball(white, 39, y, 15, 9)); p.poly([[29, y + 4], [36, y + 8], [32, y + 9], [27, y + 5]], shade)
      p.poly([[42, y - 12], [54, y - 12], [52, y + 1], [47, y + 4], [43, y - 1]], ball(black, 48, y - 5, 7, 8))
      before(p, q => { spoon(q, 34, y - 4, -5) })
      before(p, q => { q.poly([[46, y - 7], [39, y - 9], [30, y - 7], [22, y - 2], [13, y + 2 + wag * 0.3], [21, y + 4], [32, y + 4], [41, y + 1]], (u, v) => (u > 36 - (v - y) * 0.6 ? (v < y - 7 ? lit(white, 0.92) : white) : v > y + 1 ? gloss : v > y - 2 ? teal : black)) })
      p.line(18, y + 2, 33, y + 1, lit(gloss, 1.4)); p.line(20, y + 3, 31, y + 3, black); p.line(26, y - 1, 34, y - 2, black)
      const hx = 50, hy = 16 + d + (s ? 0 : 0)
      before(p, q => { orb(q, hx, hy, 8, 7.4, black); q.poly([[hx + 5, hy - 3], [hx + 11, hy - 1], [hx + 15, hy + 2], [hx + 14, hy + 4], [hx + 9, hy + 2], [hx + 5, hy + 3]], beak); q.poly([[hx + 5, hy + 2], [hx + 12, hy + 4], [hx + 10, hy + 5], [hx + 5, hy + 4]], lit(beak, 0.75)) })
      p.line(hx + 7, hy - 2, hx + 12, hy, lit(beak, 1.4)); p.line(hx - 5, hy - 3, hx - 1, hy - 6, gloss); p.rect(hx + 1, hy - 3, 4, 4, white); p.rect(hx + 3, hy - 2, 2, 2, INK); p.rect(hx + 1, hy - 4, 5, 1, INK)
      before(p, q => crown(q, hx - 7, hy - 3, 10, -0.35)); before(p, q => jewel(q, hx + 11, hy + 4))
      return
    }
    const y = 28 + d, sway = s * 2
    const tail = (q: Pixels) => { q.poly([[cx - 3, y - 2], [cx + 3, y - 2], [cx + 6 + sway, foot - 5], [cx + sway, foot], [cx - 6 + sway, foot - 5]], (u) => (u < cx - 2 + sway * 0.5 ? gloss : u > cx + 1 + sway * 0.5 ? black : teal)); q.line(cx, y + 4, cx + sway, foot - 3, lit(gloss, 1.3)); for (const v of [6, 12]) q.rect(cx - 3 + sway * v / 18, y + v, 7, 1, black) }
    if (!back) p.poly([[cx + 6, y + 4], [cx + 10, y + 1], [cx + 22 + s, y + 12], [cx + 22 + s, y + 16], [cx + 18 + s, y + 15]], (u, v) => ((u + v) % 7 < 2 ? teal : gloss))
    for (const e of [-1, 1]) { const l = e * s > 0 ? 3 : 0, x = cx + e * 5; p.rect(x - 1, y + 8, 2, foot - y - 8 - l, lit(shank, e < 0 ? 1.15 : 0.85)); for (const u of back ? [0] : [-3, 0, 3]) p.line(x - 0.5, foot - 2 - l, x + u - 0.5, foot - l, shank, 2); if (e < 0 !== back) p.rect(x - 2, foot - 6 - l, 4, 1, GOLD) }
    if (back) {
      orb(p, cx, y, 13, 11, black)
      before(p, q => { for (const e of [-1, 1]) { q.poly([[cx + e * 5, y - 9], [cx + e * 13, y - 5], [cx + e * 16, y + 3], [cx + e * 13, y + 9], [cx + e * 7, y + 12], [cx + e * 2, y + 3]], (u, v) => (v < y - 2 + Math.abs(u - cx) * 0.25 && Math.abs(u - cx) > 3 ? white : v > y + 6 ? gloss : v > y + 3 ? teal : black)); q.line(cx + e * 12, y + 4, cx + e * 4, y + 11, lit(gloss, 1.4)) } })
      before(p, tail)
      before(p, q => spoon(q, cx - 14, y - 2, -3))
    } else {
      orb(p, cx, y, 13, 11.5, white); p.ellipse(cx, y - 6, 10, 6.5, ball(black, cx, y - 6, 10, 7)); p.poly([[cx - 7, y - 3], [cx + 7, y - 3], [cx, y + 3]], black); for (const [u, v] of [[-5, 5], [0, 7], [5, 5], [-2, 4], [3, 3]]) p.rect(cx + u - 1, y + v, 2, 1, shade)
      before(p, q => spoon(q, cx + 13, y - 2, 3))
      before(p, q => { for (const e of [-1, 1]) q.poly([[cx + e * 9, y - 8], [cx + e * 14, y - 4], [cx + e * 16, y + 3], [cx + e * 14, y + 10], [cx + e * 11, y + 5]], (u, v) => (v < y - 1 ? (e < 0 ? white : shade) : v > y + 4 ? gloss : (u + v) % 4 ? black : teal)) })
    }
    const hy = 15 + d, turn = back ? 0 : s
    before(p, q => orb(q, cx + turn, hy, 9.4, 8, black))
    p.line(cx - 6 + turn, hy - 3, cx - 3 + turn, hy - 6, gloss)
    if (back) { before(p, q => crown(q, cx - 3, hy - 6, 10, 0.3)); return }
    for (const e of [-1, 1]) { const x = e < 0 ? cx - 8 + turn : cx + 4 + turn; p.rect(x, hy - 2, 4, 4, white); p.rect(x + 1, hy - 1, 2, 2, INK); p.rect(x, hy - 2, 4, 1, e < 0 ? white : INK) }
    before(p, q => { q.poly([[cx - 3 + turn, hy], [cx + 3 + turn, hy], [cx + 2 + turn, hy + 5], [cx + turn, hy + 8], [cx - 2 + turn, hy + 5]], slab(lit(beak, 1.25), cx - 3 + turn, 6)) })
    before(p, q => jewel(q, cx + turn, hy + 7)); before(p, q => crown(q, cx - 7 + turn, hy - 5, 11, -0.3))
  } },

  /** A stooped horror of violet metal, all sockets and cables, with a long grinning head; its elbows and knees are nothing but lightning. */
  phyrexianNegator: { w: 70, h: 62, body: 34, glow: 0.1, paint(p, view, step) {
    const cx = 35, foot = 60, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const hull = hex('#66558a'), dark = hex('#40325a'), pale = hex('#9c8cba'), hole = hex('#3a1420'), rust = hex('#a2414c'), tooth = hex('#f2ecdc'), edge = hex('#cfc4e0')
    const [ea, eb, ka, kb] = joints(view, step)
    const socket = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r + 1.6, r + 1.6, ball(pale, x, y, r + 1.6, r + 1.6)); q.ellipse(x, y, r, r, hole); q.ellipse(x + 0.6, y + 0.8, r * 0.62, r * 0.62, rust); q.set(x - 1, y - 1, hex('#e08a90')) }
    // Four long blades to a hand, spread wide.
    const claws = (q: Pixels, x: number, y: number, f: RGB, dir: number) => { const at: Pt[] = side ? [[1, 13], [6, 12], [11, 9], [13, 4]] : [[-7, 9], [-3, 13], [2, 13], [6, 8]]; for (const [u, v] of at) { const by: Pt = side ? [x + dir * u * 0.9, y - 1] : [x + dir * u * 1.2, y + v * 0.3]; bow(q, [x, y], by, [x + dir * u, y + v], 2, f); q.set(x + dir * u, y + v, edge) } q.ellipse(x + 0.5, y, 2.6, 2.4, f) }
    const hoof = (q: Pixels, x: number, y: number, f: RGB) => { if (side) { q.poly([[x - 2, y - 4], [x + 2, y - 4], [x + 9, y + 1], [x - 3, y + 1]], f); q.rect(x + 6, y, 4, 1, edge) } else { q.poly([[x - 2, y - 4], [x + 2, y - 4], [x + 5, y + 1], [x - 5, y + 1]], f); for (const u of [-5, 0, 4]) q.rect(x + u, y, 1, 1, edge) } }
    if (side) {
      for (const [u, v, x, y] of [[4, -8, 10, 40], [14, -8, 13, 32], [-4, 4, 14, 46]]) bow(p, [34, 13 + d], [u - s, v], [x, y + d], 1, u === 4 ? pale : hull)
      const shin = (q: Pixels, k: Pt, l: number, f: RGB) => { const up = l > 0 ? 2 : 0; taper(q, [[k[0] - 1, k[1] + 3, 2.6], [k[0] - 5 + l, foot - 5 - up, 1.8]], f); hoof(q, k[0] - 5 + l, foot - 1 - up, f) }
      taper(p, [[20, 34 + d, 4.4], [kb[0] + 1, kb[1] - 4, 3]], dark); shin(p, kb, -s, dark)
      taper(p, [[23, 20 + d, 3], [eb[0] + 1, eb[1] - 4, 2.2]], dark); taper(p, [[eb[0] - 1, eb[1] + 3, 2.2], [eb[0] - 4, eb[1] + 8, 1.6]], dark); p.poly([[eb[0] - 7, eb[1] + 7], [eb[0] - 2, eb[1] + 7], [eb[0] - 9, eb[1] + 20]], dark)
      p.poly([[13, 21 + d], [19, 12 + d], [28, 10 + d], [35, 16 + d], [34, 27 + d], [28, 34 + d], [21, 38 + d], [14, 32 + d]], ball(hull, 24, 23 + d, 12, 15))
      before(p, q => { taper(q, [[24, 35 + d, 5], [ka[0] - 1, ka[1] - 4, 3.2]], hull) }); before(p, q => shin(q, ka, s, hull))
      p.line(16, 20 + d, 20, 22 + d, pale); p.line(15, 26 + d, 17, 31 + d, dark)
      const hx = 57, hy = 21 + d
      before(p, q => {
        q.poly([[hx - 9, hy + 3], [hx + 4, hy + 3], [hx + 2, hy + 7 + d], [hx - 4, hy + 9 + d], [hx - 9, hy + 6]], dark); q.poly([[hx - 7, hy + 7 + d], [hx - 2, hy + 7 + d], [hx - 4, hy + 13 + d], [hx - 9, hy + 21 + d], [hx - 8, hy + 14 + d]], pale)
        q.poly([[30, 11 + d], [40, 9 + d], [48, 11 + d], [hx - 1, hy - 9], [hx + 4, hy + 2], [hx - 8, hy + 4], [46, 23 + d], [34, 23 + d]], (u, v) => (v < 11 + d + (u - 40) * 0.1 ? pale : v > 19 + d ? dark : hull)); orb(q, hx, hy - 3, 6.4, 6.4, pale)
      })
      p.rect(hx - 8, hy + 3, 13, 1, INK); for (let i = 0; i < 6; i++) { p.rect(hx - 7 + i * 2, hy + 3, 1, 2, tooth); if (i < 5) p.rect(hx - 6 + i * 2, hy + 5 + d, 1, 2, tooth) }
      p.line(hx - 9, hy - 5, hx - 7, hy - 1, dark); p.line(hx - 12, hy - 7, hx - 10, hy - 3, dark)
      socket(p, 28, 14 + d, 4); socket(p, 23, 27 + d, 4)
      before(p, q => { orb(q, 32, 24 + d, 4.4, 4.2, hull); taper(q, [[32, 25 + d, 3.4], [ea[0] - 2, ea[1] - 4, 2.4]], hull) }); before(p, q => { taper(q, [[ea[0] + 2, ea[1] + 3, 2.4], [ea[0] + 6, ea[1] + 6, 1.8]], hull); claws(q, ea[0] + 8, ea[1] + 7 - s, pale, 1) })
      return
    }
    for (const e of [-1, 1]) for (const [u, v, y] of [[22, -12, 24], [30, -2, 34]]) bow(p, [cx + e * 4, 13 + d], [cx + e * u, v], [cx + e * (u - 5) + s * 0.5, y + d], 1, u === 22 ? pale : hull)
    for (const [k, e] of [[ka, -1], [kb, 1]] as [Pt, number][]) { const f = lit(hull, (e < 0) ? 1 : 0.76); taper(p, [[cx + e * 5, 36 + d, 4.6], [k[0], k[1] - 4, 3]], f); const up = e * s < 0 ? 2 : 0; taper(p, [[k[0] + e, k[1] + 3, 2.6], [k[0] + e * 2, foot - 5 - up, 1.8]], f); hoof(p, k[0] + e * 2, foot - 1 - up, f) }
    const arms = () => { for (const [k, e] of [[ea, -1], [eb, 1]] as [Pt, number][]) { const f = lit(hull, e < 0 ? 1 : 0.8); before(p, q => taper(q, [[cx + e * 11, 20 + d, 3.6], [k[0] - e, k[1] - 4, 2.2]], f)); before(p, q => { taper(q, [[k[0], k[1] + 3, 2.2], [k[0], k[1] + 9, 1.6]], f); claws(q, k[0], k[1] + 11, e < 0 ? pale : lit(pale, 0.8), -e) }) } }
    if (back) arms()
    p.poly([[cx - 11, 17 + d], [cx - 5, 11 + d], [cx + 5, 11 + d], [cx + 11, 17 + d], [cx + 9, 27 + d], [cx + 4, 34 + d], [cx + 6, 39 + d], [cx - 6, 39 + d], [cx - 4, 34 + d], [cx - 9, 27 + d]], ball(hull, cx, 25 + d, 12, 13))
    if (!back) arms()
    if (back) {
      for (const e of [-1, 1]) { socket(p, cx + e * 6, 21 + d, 3.6); p.line(cx + e * 3, 29 + d, cx + e * 7, 28 + d, dark) }
      before(p, q => { for (let i = 0; i < 6; i++) q.poly([[cx - 3, 18 + i * 3.6 + d], [cx, 15 + i * 3.6 + d], [cx + 3, 18 + i * 3.6 + d], [cx, 20 + i * 3.6 + d]], pale) })
      before(p, q => { orb(q, cx, 12 + d, 6.4, 5.4, pale); q.poly([[cx - 6, 11 + d], [cx + 6, 11 + d], [cx + 3, 17 + d], [cx - 3, 17 + d]], hull) }); p.line(cx, 8 + d, cx, 15 + d, dark)
      return
    }
    for (const e of [-1, 1]) { socket(p, cx + e * 9, 18 + d, 3.4); for (let i = 0; i < 3; i++) p.line(cx + e * 3, 31 + i * 2 + d, cx + e * 6, 30 + i * 2 + d, dark) }
    const hy = 21 + d
    before(p, q => { q.poly([[cx - 5, hy + 2], [cx + 5, hy + 2], [cx + 4, hy + 9 + d], [cx - 4, hy + 9 + d]], dark); q.poly([[cx - 3, hy + 8 + d], [cx + 3, hy + 8 + d], [cx + 1, hy + 14 + d], [cx, hy + 23 + d], [cx - 1, hy + 14 + d]], (u) => (u < cx ? edge : pale)); q.ellipse(cx, hy - 4, 7, 8.4, ball(pale, cx, hy - 4, 7, 8.4)); q.poly([[cx - 7, hy - 3], [cx + 7, hy - 3], [cx + 6, hy + 3], [cx - 6, hy + 3]], slab(pale, cx - 7, 14)) })
    p.poly([[cx - 6, hy + 2], [cx + 6, hy + 2], [cx + 4, hy + 8 + d], [cx - 4, hy + 8 + d]], INK); for (let i = 0; i < 6; i++) p.rect(cx - 5 + i * 2, hy + 2, 1, 2 + (i === 0 || i === 5 ? 1 : 0), tooth); for (let i = 0; i < 4; i++) p.rect(cx - 4 + i * 2, hy + 6 + d, 1, 2, tooth)
    p.rect(cx - 1, hy - 11, 2, 6, lit(pale, 1.25)); p.line(cx - 6, hy - 4, cx - 2, hy - 1, INK, 1); p.line(cx + 5, hy - 4, cx + 1, hy - 1, INK, 1); p.rect(cx - 1, hy - 1, 2, 2, dark)
  }, spark(p, view, step) {
    const volt = hex('#ffe23a'), d = sink(step), cx = 35
    joints(view, step).forEach(([x, y], i) => {
      const k = (i + step) % 2 ? 1 : -1
      p.line(x - k, y - 3, x + k * 2, y - 1, volt); p.line(x + k * 2, y - 1, x - k * 2, y + 1, volt); p.line(x - k * 2, y + 1, x + k, y + 3, volt); p.rect(x, y - 1, 1, 2, WHITE)
      if ((i + step) % 3 === 0) { p.set(x + k * 4, y - 2, volt); p.set(x - k * 4, y + 1, volt); p.set(x - k * 5, y + 2, volt) }
    })
    if (view === 'side') { for (let i = 0; i < 4; i++) p.line(38 + i * 3 + 1, 14 + d, 38 + i * 3, 17 + d, volt); p.line(57, 18 + d, 61, 19 + d, volt); p.set(60, 18 + d, WHITE); p.set(59, 17 + d, volt) } else if (view === 'front') for (const e of [-1, 1]) { p.rect(cx + e * 4 - 1, 19 + d, 2, 1, volt); p.set(cx + e * 4 - (e < 0 ? 0 : 1), 18 + d, volt) }
  } },

  /** A red dragon walking with its wings folded about it like a cloak, its arms full of gold that it lets nobody look at. */
  covetousDragon: { w: 80, h: 66, body: 37, paint(p, view, step) {
    const cx = 40, foot = 64, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const red = hex('#cb3a26'), dim = hex('#8b211d'), lite = hex('#ee6a40'), sail = hex('#b52c22'), rib = hex('#e2583a'), belly = hex('#e79a55'), horn = hex('#e8a03a'), claw = hex('#f3d9a0'), mouth = hex('#4a1016'), coin = hex('#ffd24a')
    const heap = (q: Pixels, x: number, y: number, r: number) => {
      q.line(x - r * 0.4, y - 2, x - r * 0.9, y - 12, hex('#ffe58a'), 2); q.rect(x - r * 0.9 - 2, y - 13, 6, 2, GOLD); q.poly([[x + r * 0.2, y - 12], [x + r * 0.2 + 7, y - 12], [x + r * 0.2 + 5, y - 7], [x + r * 0.2 + 2, y - 7]], (u) => (u < x + r * 0.2 + 3 ? hex('#ffe58a') : GOLD)); q.rect(x + r * 0.2 + 3, y - 8, 1, 4, GOLD)
      q.ellipse(x, y, r, 6.5, ball(GOLD, x, y, r, 7)); for (let i = 0; i < 9; i++) { const u = x + Math.sin(i * 2.4) * r * 0.75, v = y - 3 + Math.cos(i * 1.7) * 4; q.rect(u - 1, v, 3, 2, i % 3 ? coin : hex('#fff0a0')); q.rect(u - 1, v + 2, 3, 1, hex('#a8701e')) }
      q.rect(x - 4, y - 3, 3, 3, RUBY); q.set(x - 4, y - 3, WHITE); q.rect(x + 3, y + 1, 3, 3, hex('#3fb07a')); q.set(x + 3, y + 1, WHITE)
    }
    const foots = (q: Pixels, x: number, l: number, tone: number) => { const up = l > 0 ? 3 : 0; q.poly(side ? [[x - 4, foot - 5 - up], [x + 4, foot - 5 - up], [x + 9, foot - up], [x - 4, foot - up]] : [[x - 4, foot - 5 - up], [x + 4, foot - 5 - up], [x + 6, foot - up], [x - 6, foot - up]], lit(red, tone)); for (let i = 0; i < 3; i++) q.rect(side ? x + 3 + i * 2.5 : x - 5 + i * 4, foot - 1 - up, 2, 2, claw) }
    const cup = (q: Pixels, x: number, y: number) => { q.poly([[x - 3, y - 9], [x + 4, y - 9], [x + 2, y - 4], [x - 1, y - 4]], (u) => (u < x ? hex('#ffe58a') : GOLD)); q.rect(x, y - 4, 1, 3, GOLD); q.rect(x - 2, y - 1, 5, 1, GOLD) }
    if (side) {
      // The tail has a goblet of its own.
      before(p, q => { taper(q, [[26, 48 + d, 6], [17, 56, 4.4], [9, 57, 3.2], [5, 50 + s, 2.4], [8, 44 + s, 1.8], [12, 45 + s, 1.3]], ball(red, 16, 52, 16, 9)) }); before(p, q => cup(q, 9, 46 + s)); p.rect(6, 43 + s, 5, 2, red)
      taper(p, [[36, 48 + d, 6], [40 - s * 3, 55, 4], [36 - s * 4, foot - 4, 3]], dim); foots(p, 37 - s * 4, -s, 0.68)
      p.poly([[44, 34 + d], [38, 24 + d], [41, 7 + d], [50, 14 + d], [53, 26 + d]], dim); p.line(41, 8 + d, 47, 5 + d, horn, 2)
      p.poly([[24, 34 + d], [30, 22 + d], [40, 18 + d], [48, 22 + d], [51, 32 + d], [48, 44 + d], [38, 53 + d], [26, 52 + d]], ball(red, 37, 35 + d, 15, 18)); p.poly([[48, 26 + d], [51, 32 + d], [48, 44 + d], [41, 51 + d], [42, 38 + d]], belly); for (let i = 0; i < 5; i++) p.line(43, 31 + i * 4 + d, 50, 30 + i * 4 + d, lit(belly, 0.72))
      before(p, q => { taper(q, [[34, 47 + d, 7], [38 + s * 3, 54, 4.6], [34 + s * 4, foot - 4, 3.2]], ball(red, 35, 50, 8, 9)); foots(q, 35 + s * 4, s, 1) })
      before(p, q => heap(q, 58, 46 + d, 10))
      // The near wing, folded high, with its thumb hooked over.
      before(p, q => { q.poly([[40, 26 + d], [33, 5 + d], [27, 9 + d], [18, 26 + d], [12, 48 + d + s], [18, 46 + d], [22, 53 + d + s], [28, 47 + d], [35, 50 + d], [38, 38 + d]], (u, v) => { const t = (u - 33) + (v - 6) * 0.36; return Math.round(t + 40) % 7 < 2 ? rib : t < -9 ? lit(sail, 0.8) : sail }); q.line(40, 27 + d, 33, 6 + d, lite, 3); q.line(33, 5 + d, 16, 40 + d, rib, 1) }); p.line(33, 5 + d, 40, 3 + d, horn, 2); p.set(42, 4 + d, horn)
      for (const [x, y] of [[46, 19], [50, 15], [55, 14]]) p.poly([[x - 3, y + 5 + d], [x - 4, y - 3 + d], [x + 3, y + 3 + d]], dim)
      before(p, q => taper(q, [[43, 26 + d, 6], [50, 20 + d, 5], [55, 19 + d, 4.4], [59, 23 + d, 4]], ball(red, 51, 22, 10, 7)))
      const hx = 61, hy = 24 + d
      before(p, q => { bow(q, [hx - 4, hy - 4], [hx - 12, hy - 8], [hx - 14, hy - 17], 3, lit(horn, 0.75)) }); before(p, q => { q.poly([[hx - 6, hy - 5], [hx + 1, hy - 6], [hx + 7, hy - 1], [hx + 16, hy + 3], [hx + 16, hy + 6], [hx + 7, hy + 6], [hx - 5, hy + 5]], ball(red, hx + 2, hy, 13, 7)); q.poly([[hx - 5, hy + 4], [hx + 4, hy + 7], [hx + 13, hy + 9 + d], [hx + 11, hy + 11 + d], [hx, hy + 10], [hx - 5, hy + 7]], dim) })
      p.poly([[hx + 2, hy + 5], [hx + 14, hy + 6], [hx + 11, hy + 9 + d], [hx + 4, hy + 7]], mouth); for (let i = 0; i < 5; i++) p.rect(hx + 4 + i * 2.4, hy + 5, 1, 2, WHITE); p.set(hx + 14, hy + 2, INK); p.rect(hx + 2, hy - 3, 5, 3, INK); p.rect(hx + 3, hy - 2, 3, 2, FLAME); p.rect(hx + (s < 0 ? 3 : 5), hy - 2, 1, 2, INK); p.line(hx + 1, hy - 4, hx + 7, hy - 2, lite)
      before(p, q => bow(q, [hx - 5, hy - 4], [hx - 11, hy - 10], [hx - 9, hy - 20], 4, horn))
      before(p, q => { taper(q, [[44, 33 + d, 4], [48, 42 + d, 3.4], [58, 48 + d, 3]], red); for (let i = 0; i < 3; i++) q.line(58, 46 + i * 2 + d, 63 - (i % 2), 45 + i * 2.6 + d, i ? red : lite, 2) }); for (let i = 0; i < 3; i++) p.rect(64 - (i % 2), 45 + i * 2.6 + d, 2, 1, claw)
      return
    }
    const wing = (q: Pixels, e: number) => { const t = e < 0 ? 1 : 0.82; q.poly([[cx + e * 7, 25 + d], [cx + e * 17, 7 + d], [cx + e * 23, 12 + d], [cx + e * 27, 30 + d], [cx + e * 28, 53 + d + e * s], [cx + e * 22, 49 + d], [cx + e * 17, 56 + d - e * s], [cx + e * 13, 48 + d], [cx + e * 9, 46 + d]], (u, v) => { const k = Math.abs(u - cx) - 15 - (v - 8) * 0.18; return lit(Math.round(k + 40) % 6 < 1 ? rib : k > 3 ? lit(sail, 0.82) : sail, t) }); q.line(cx + e * 8 - 1, 25 + d, cx + e * 17 - 1, 8 + d, lit(lite, t), 3) }
    const thumb = (e: number) => { p.line(cx + e * 17, 7 + d, cx + e * 10, 4 + d, horn, 2); p.set(cx + e * 9, 5 + d, horn) }
    const leg = (e: number) => { const l = e * s; taper(p, [[cx + e * 8, 50 + d, 6], [cx + e * 10, foot - 5 - (l > 0 ? 3 : 0), 4]], lit(red, e < 0 ? 0.9 : 0.7)); foots(p, cx + e * 10, l, e < 0 ? 1 : 0.8) }
    if (back) {
      heap(p, cx - 1, 43 + d, 25); leg(-1); leg(1)
      orb(p, cx, 36 + d, 13, 17, red)
      const hy = 17 + d
      for (const e of [-1, 1]) bow(p, [cx + e * 4 - 1, hy - 3], [cx + e * 9, hy - 7], [cx + e * 8, hy - 15], 4, lit(horn, e < 0 ? 1 : 0.8)); before(p, q => orb(q, cx, hy, 7, 6, red))
      before(p, q => wing(q, -1)); before(p, q => wing(q, 1)); thumb(-1); thumb(1)
      for (let i = 0; i < 8; i++) before(p, q => q.poly([[cx - 3, 20 + i * 4 + d], [cx, 14 + i * 4 + d], [cx + 3, 20 + i * 4 + d]], i % 2 ? dim : lite))
      before(p, q => taper(q, [[cx, 47 + d, 5.4], [cx + 3, 55, 4.4], [cx + 13, 59, 3.4], [cx + 24, 57, 2.6], [cx + 29, 50 + s, 2], [cx + 26, 45 + s, 1.4]], ball(red, cx + 12, 54, 18, 8))); before(p, q => cup(q, cx + 27, 46 + s)); p.rect(cx + 25, 43 + s, 5, 2, red)
      return
    }
    before(p, q => taper(q, [[cx + 8, 58, 3.6], [cx + 20, 60, 3.2], [cx + 30, 56, 2.6], [cx + 33, 49 + s, 2], [cx + 30, 44 + s, 1.4]], ball(red, cx + 24, 55, 12, 8)))
    leg(-1); leg(1)
    wing(p, -1); wing(p, 1); thumb(-1); thumb(1); before(p, q => cup(q, cx + 32, 46 + s)); p.rect(cx + 30, 43 + s, 5, 2, red)
    before(p, q => { q.poly([[cx - 12, 34 + d], [cx - 8, 20 + d], [cx, 13 + d], [cx + 8, 20 + d], [cx + 12, 34 + d], [cx + 10, 54 + d], [cx - 10, 54 + d]], ball(red, cx, 33 + d, 13, 20)); for (const [u, v] of [[-7, 19], [-4, 15], [0, 12], [4, 15], [7, 19]]) q.poly([[cx + u - 2, v + 3 + d], [cx + u * 1.3, v - 3 + d], [cx + u + 2, v + 3 + d]], dim) })
    p.poly([[cx - 7, 40 + d], [cx + 7, 40 + d], [cx + 5, 56 + d], [cx - 5, 56 + d]], belly); for (let i = 0; i < 4; i++) p.rect(cx - 6, 53 + i + d - i % 2, 12, 1, i % 2 ? belly : lit(belly, 0.72))
    before(p, q => heap(q, cx, 46 + d, 15))
    for (const e of [-1, 1]) before(p, q => { taper(q, [[cx + e * 12, 34 + d, 4], [cx + e * 17, 44 + d, 3.6], [cx + e * 9, 52 + d, 3]], lit(red, e < 0 ? 1.05 : 0.82)); for (let i = 0; i < 3; i++) { q.line(cx + e * 8, 50 + i * 2 + d, cx + e * 4, 49 + i * 2.6 + d, lit(i ? red : lite, e < 0 ? 1 : 0.85), 2); q.rect(cx + e * 3 - (e > 0 ? 0 : 1), 49 + i * 2.6 + d, 2, 1, claw) } })
    const hy = 26 + d, look = [0, 1, 0, -1][step]
    for (const e of [-1, 1]) before(p, q => bow(q, [cx + e * 5 - 1, hy - 5], [cx + e * 13, hy - 9], [cx + e * 11 - 1, hy - 20], 4, lit(horn, e < 0 ? 1 : 0.82)))
    before(p, q => { for (const e of [-1, 1]) q.poly([[cx + e * 6, hy - 3], [cx + e * 14, hy - 4], [cx + e * 7, hy + 4]], lit(dim, 1.2)); q.poly([[cx - 6, hy - 7], [cx + 6, hy - 7], [cx + 9, hy - 1], [cx + 6, hy + 4], [cx + 5, hy + 11], [cx - 5, hy + 11], [cx - 6, hy + 4], [cx - 9, hy - 1]], ball(red, cx, hy, 9, 11)) })
    p.poly([[cx - 2, hy - 6], [cx + 2, hy - 6], [cx + 3, hy + 6], [cx - 3, hy + 6]], lite); p.rect(cx - 3, hy + 6, 1, 2, INK); p.rect(cx + 2, hy + 6, 1, 2, INK)
    for (const e of [-1, 1]) { const x = e < 0 ? cx - 7 : cx + 3; p.rect(x, hy - 3, 4, 4, INK); p.rect(x, hy - 2, 4, 2, FLAME); p.rect(x + 1 + (look > 0 ? 1 : look < 0 ? -1 : 0) + (look ? 0 : e < 0 ? 1 : 0), hy - 2, 1, 2, INK); p.line(cx + e * 8 - (e > 0 ? 1 : 0), hy - 5, cx + e * 3 - (e > 0 ? 1 : 0), hy - 3, dim, 1) }
    p.rect(cx - 5, hy + 9, 10, 2, mouth); for (let i = 0; i < 5; i++) p.rect(cx - 5 + i * 2 + (i > 2 ? 1 : 0), hy + 9, 1, 2, WHITE)
  }, spark(p, view, step) {
    const d = sink(step), at: Pt[] = view === 'side' ? [[52, 36], [63, 42], [57, 44], [66, 48]] : view === 'front' ? [[29, 44], [50, 42], [37, 47], [47, 47]] : [[64, 38], [69, 41], [66, 44], [70, 37]], [x, y] = at[step]
    p.rect(x - 1, y + d, 3, 1, WHITE); p.rect(x, y - 1 + d, 1, 3, WHITE)
  } },
} satisfies Record<string, Beast>
