import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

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
/** A lock, horn or tail along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** Something round and long, shaded across: `f` is told how far along, and from -1 (away from the light) to 1. */
const tube = (p: Pixels, c: Pt[], r: (t: number) => number, f: (t: number, k: number, i: number) => RGB) => c.forEach(([x, y], i) => {
  const a = c[Math.max(0, i - 1)], b = c[Math.min(c.length - 1, i + 1)], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, nx = -(b[1] - a[1]) / l, ny = (b[0] - a[0]) / l, t = i / (c.length - 1), R = r(t)
  for (let v = -R; v <= R; v += 0.5) p.set(x + nx * v, y + ny * v, f(t, (v / R) * (nx * -0.4 + ny * -0.9), i))
})
/** A long splinter of something black, with a pale edge where the light catches it. */
const shard = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, dark: RGB, edge: RGB) => {
  const l = Math.hypot(x1 - x0, y1 - y0) || 1, n: Pt = [-(y1 - y0) / l, (x1 - x0) / l], up = n[1] > 0 || (n[1] === 0 && n[0] > 0) ? -1 : 1, mx = x0 + (x1 - x0) * 0.35, my = y0 + (y1 - y0) * 0.35
  q.poly([[x0 - n[0] * wide * 0.35, y0 - n[1] * wide * 0.35], [mx - n[0] * wide * 0.5, my - n[1] * wide * 0.5], [x1, y1], [mx + n[0] * wide * 0.5, my + n[1] * wide * 0.5], [x0 + n[0] * wide * 0.35, y0 + n[1] * wide * 0.35]], dark)
  q.line(mx + n[0] * up * (wide * 0.5 - 0.8), my + n[1] * up * (wide * 0.5 - 0.8), x1, y1, edge)
}
/** Always the same number from 0 to 1 for the same place. */
const chance = (a: number, b: number) => { const v = Math.sin(a * 127.1 + b * 311.7) * 43758.5453; return v - Math.floor(v) }

/** Alara Reborn. */
export const REBORN = {
  /** The elf everybody was sorry to see: a stern orange face, violet eyes, a long pink ear, and a storm of dark braids blown to one side; tattoos around her bare arms, great pewter cuffs, a pewter plate on a dark leather vest, and a curved blade. */
  bloodbraidElf: { w: 84, h: 80, body: 54, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 78, cx = 42, back = view === 'back', side = view === 'side', w = [0, 1.6, 0.4, -1.4][step % 4]
    const skin = hex('#dd8f55'), hi = hex('#f8be7c'), lo = hex('#a2573b'), braid = hex('#35202e'), red = hex('#682b40'), vest = hex('#4b3329'), olive = hex('#7a6434'), pewter = hex('#a3a9bb'), ink = hex('#4a2536'), ear = hex('#e57f76'), gold = hex('#d9b04a')
    const flesh = (x: number, y: number, rx: number, ry: number, t = 1): Fill => (u, v) => { const k = ((u - x) / rx) * 0.6 + ((v - y) / ry) * 0.7; return lit(k < -0.35 ? hi : k > 0.5 ? lo : skin, t) }
    const lock = (at: Pt[], wide = 4, k = 0) => before(p, q => tube(q, curve(at), t => Math.max(0.8, (wide / 2) * (1.05 - t * 0.7)), (t, c, i) => ((i + k) % 6 < 1 ? lit(braid, 0.62) : c > 0.1 ? (t > 0.75 ? hex('#964250') : red) : braid)))
    const cuff = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, b, 6, (x, y) => ((x + y) % 4 < 1 ? lit(pewter, 0.66) : pewter), 8); const l = Math.hypot(b[0] - a[0], b[1] - a[1]), n: Pt = [-(b[1] - a[1]) / l, (b[0] - a[0]) / l]; q.line(b[0] - n[0] * 3.5, b[1] - n[1] * 3.5, b[0] + n[0] * 3.5, b[1] + n[1] * 3.5, lit(pewter, 1.5)); q.line(a[0] - n[0] * 2.5, a[1] - n[1] * 2.5, a[0] + n[0] * 2.5, a[1] + n[1] * 2.5, lit(pewter, 0.55)) }
    const arm = (a: Pt, b: Pt, c: Pt, t = 1, marks = false) => before(p, q => {
      limb(q, [a, b, c], 6, flesh(a[0], (a[1] + b[1]) / 2, 5, 9, t), 4)
      if (marks) for (const k of [0.15, 0.5, 0.82]) { const x = a[0] + (b[0] - a[0]) * k, y = a[1] + (b[1] - a[1]) * k; q.line(x - 3, y + 1, x, y - 1, ink); q.line(x, y - 1, x + 2, y + 1, ink) }
      const m: Pt = [b[0] + (c[0] - b[0]) * 0.35, b[1] + (c[1] - b[1]) * 0.35]; cuff(q, m, [b[0] + (c[0] - b[0]) * 0.92, b[1] + (c[1] - b[1]) * 0.92]); q.ellipse(c[0] + (c[0] - b[0]) * 0.2, c[1] + 2, 2.6, 2.6, lit(skin, t))
    })
    const sword = (h: Pt, e: number) => before(p, q => { const c = curve([[h[0] - e * 3, h[1] - 1], [h[0] + e * 6, h[1] + 3], [h[0] + e * 15, h[1]], [h[0] + e * 22, h[1] - 10]], 18); tube(q, c, t => (t < 0.2 ? 1 : Math.max(0.6, 2.8 * (1 - (t - 0.2) * 0.9))), (t, k) => (t < 0.18 ? hex('#7a4a2a') : t < 0.24 ? gold : k > 0.2 ? WHITE : k < -0.4 ? gold : hex('#c9d0de'))) })
    const leg = (x: number, x1: number, lift: number, t: number, toe: number) => before(p, q => { const f = foot - lift; limb(q, [[x, 54 + d], [(x + x1) / 2 + toe, 64 + d], [x1, f - 3]], 7, lit(vest, t * 1.1), 5); bar(q, [x1, f - 12], [x1, f - 1], 6, lit(hex('#7a4e30'), t)); q.rect(x1 - 3 + Math.min(0, toe), f - 3, 6 + Math.abs(toe), 3, lit(hex('#5d3a26'), t)); q.rect(x1 - 3, f - 12, 6, 1, lit(gold, t * 0.8)) })
    const skirt = (l: number, r: number) => before(p, q => { const at: Pt[] = [[l, 51 + d], [r, 51 + d]], n = 5; for (let i = 0; i <= n; i++) { const x = r + 3 - ((r - l + 6) * i) / n; at.push([x + w * 0.5, 62 + d + [2, 4, 1, 3, 6, 1][i]]); if (i < n) at.push([x - (r - l + 6) / n / 2, 58 + d]) } q.poly(at, (x, y) => ((Math.round(x * 1.4 + y * 0.3) + 90) % 6 < 2 ? lit(olive, 0.62) : x < l + 4 ? lit(olive, 1.2) : olive)) })
    if (side) {
      const x = 42, hx = 46, hy = 24 + d
      for (const [i, t] of ([[-19, 4], [-31, 9], [-37, 19], [-33, 29], [-27, 38]] as Pt[]).entries()) lock([[hx - 2, hy - 5 + i], [hx - 13, hy - 12 + i * 4], [hx + t[0] * 0.75, t[1] + 3 - w], [hx + t[0], t[1] + w * (i % 2 ? 1 : -1.3)]], 4.6, i)
      const h: Pt = [x + 15 - s * 2, 53 + d]; sword([h[0] + 1, h[1] + 2], 1); arm([x + 4, 40 + d], [x + 9 - s, 47 + d], h, 0.74)
      leg(x + 1, x + 3 + s * 8, s > 0 ? 2 : 0, 0.7, 2); leg(x - 1, x - s * 8, s < 0 ? 2 : 0, 1, 2); skirt(x - 7, x + 5)
      before(p, q => { q.poly([[x + 1, 30 + d], [x + 6, 30 + d], [x + 6, 39 + d], [x - 1, 39 + d]], lo); q.poly([[x - 5, 37 + d], [x + 5, 36 + d], [x + 8, 42 + d], [x + 4, 49 + d], [x + 5, 54 + d], [x - 6, 54 + d], [x - 6, 46 + d]], slab(vest, x - 6, 14)); q.poly([[x + 4, 39 + d], [x + 8, 42 + d], [x + 5, 48 + d], [x + 3, 45 + d]], pewter); q.rect(x - 6, 51 + d, 11, 2, hex('#8f8a3a')); q.rect(x + 2, 50 + d, 3, 4, gold) })
      for (const [i, t] of ([[-15, 5], [-26, 7], [-34, 14], [-36, 25], [-30, 34], [-20, 41]] as Pt[]).entries()) lock([[hx + 2 - i, hy - 9 + i * 1.5], [hx - 10, hy - 12 + i * 3.6], [hx + t[0] * 0.7, t[1] + 4 + w], [hx + t[0], t[1] - w * (i % 2 ? 1 : -1.3)]], 4.6, i * 2)
      before(p, q => { q.poly([[hx - 6, hy - 6], [hx - 2, hy - 10], [hx + 5, hy - 9], [hx + 7, hy - 3], [hx + 7, hy - 1], [hx + 10, hy + 3], [hx + 8, hy + 4], [hx + 8, hy + 7], [hx + 5, hy + 10], [hx + 1, hy + 9], [hx - 5, hy + 3]], flesh(hx + 2, hy, 9, 11)); q.rect(hx + 4, hy - 2, 3, 2, WHITE); q.rect(hx + 5, hy - 2, 2, 2, hex('#5a4fb0')); q.line(hx + 3, hy - 4, hx + 7, hy - 3, braid); q.rect(hx + 6, hy + 5, 2, 1, hex('#8c3034')); q.rect(hx + 6, hy + 6, 2, 1, hex('#c75a4e')); q.line(hx + 1, hy + 2, hx + 3, hy + 5, lo) })
      before(p, q => { q.poly([[hx - 10, hy - 7], [hx - 4, hy - 12], [hx + 2, hy - 12], [hx + 5, hy - 9], [hx + 1, hy - 7], [hx - 2, hy - 2], [hx - 4, hy + 6], [hx - 10, hy + 7]], (u, v) => ((Math.round(u - v * 0.8) + 90) % 5 < 2 ? red : braid)) })
      before(p, q => { q.poly([[hx - 2, hy - 1], [hx + 1, hy + 3], [hx - 2, hy + 4], [hx - 14, hy - 8]], ear); q.line(hx - 11, hy - 5, hx - 2, hy + 2, lit(ear, 0.7)) })
      lock([[hx + 2, hy - 11], [hx - 3, hy - 17], [hx - 10 + w, hy - 17]], 4, 3); lock([[hx + 4, hy - 9], [hx + 1, hy - 14], [hx - 6 + w, hy - 18]], 3.6, 1)
      arm([x - 1, 40 + d], [x - 3 + s * 3, 48 + d], [x + s * 6, 56 + d], 1, true); return
    }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u, hy = 24 + d
    const storm = () => {
      for (const [i, t] of ([[21, 5], [31, 9], [36, 18], [34, 28], [30, 37], [22, 43]] as Pt[]).entries()) lock([[X(3), hy - 8 + i * 1.8], [X(12), hy - 12 + i * 4.2], [X(t[0] * 0.72), t[1] + 3 + w], [X(t[0]), t[1] - w * (i % 2 ? 1 : -1.3)]], 4.6, i)
      for (const [i, t] of ([[-14, 6], [-18, 15], [-17, 26], [-15, 37]] as Pt[]).entries()) lock([[X(-3), hy - 7 + i * 2], [X(-10), hy - 9 + i * 4], [X(t[0] + 1), t[1] - 2], [X(t[0] + w * 0.8), t[1] + 3]], 4, i * 3)
    }
    const crown = () => { for (const [i, t] of ([[-9, 3], [1, 2], [10, 3]] as Pt[]).entries()) lock([[X(i * 3 - 3), hy - 9], [X(t[0] * 0.8 - 2), hy - 15], [X(t[0] + 4 + w), t[1] + 2]], 4, i * 2) }
    const limbs = () => { const h: Pt = [X(17), 54 + d + s]; sword([h[0] + e, h[1] + 2], e); arm([X(10), 40 + d], [X(15), 47 + d], h, 0.85); arm([X(-10), 40 + d], [X(-16), 47 + d], [X(-15), 55 + d - s], 1, true) }
    const walk = () => { for (const u of [-1, 1]) leg(cx + u * 4, cx + u * 6, u * s > 0 ? 3 : 0, u * e > 0 ? 0.8 : 1, u) }
    const trunk = (q: Pixels) => q.poly([[cx - 10, 38 + d], [cx - 4, 36 + d], [cx + 4, 36 + d], [cx + 10, 38 + d], [cx + 8, 45 + d], [cx + 6, 49 + d], [cx + 8, 54 + d], [cx - 8, 54 + d], [cx - 6, 49 + d], [cx - 8, 45 + d]], slab(vest, cx - 9, 19))
    const belt = (q: Pixels) => { q.rect(cx - 8, 51 + d, 16, 2, hex('#8f8a3a')); if (!back) q.rect(cx, 50 + d, 4, 4, gold) }
    if (back) {
      walk(); skirt(cx - 8, cx + 8); before(p, q => { trunk(q); belt(q); q.line(cx - 6, 39 + d, cx + 5, 50 + d, olive, 1); q.line(cx + 6, 39 + d, cx - 5, 50 + d, olive, 1) }); limbs()
      before(p, q => q.poly([[X(6), hy - 1], [X(6), hy + 4], [X(17), hy - 8]], ear)); storm()
      before(p, q => q.ellipse(cx + e * 1, hy - 1, 11, 12, (u, v) => ((Math.round(u * 1.2 + v * 0.5 * e) + 90) % 5 < 2 ? red : braid))); for (const [i, u] of [-7, -2, 3, 8].entries()) lock([[X(u * 0.7), hy - 7], [X(u + 1), hy + 4], [X(u + 4), hy + 12], [X(u + 7 + w), hy + 21 + (i % 2) * 3]], 4.4, i * 2)
      crown(); return
    }
    storm(); before(p, q => q.ellipse(X(1), hy - 2, 12, 12, braid)); walk(); skirt(cx - 8, cx + 8)
    before(p, q => {
      trunk(q); q.rect(cx - 3, 30 + d, 6, 8, lo); q.poly([[cx - 6, 37 + d], [cx + 6, 37 + d], [cx + 2, 42 + d], [cx - 2, 42 + d]], flesh(cx - 1, 38 + d, 8, 7)); q.rect(cx - 1, 38 + d, 2, 1, gold)
      q.poly([[cx - 4, 42 + d], [cx, 44 + d], [cx + 4, 42 + d], [cx + 6, 45 + d], [cx + 2, 48 + d], [cx + 1, 52 + d], [cx - 1, 52 + d], [cx - 2, 48 + d], [cx - 6, 45 + d]], x => (x < cx - 1 ? lit(pewter, 1.4) : x > cx ? lit(pewter, 0.68) : pewter)); belt(q)
    })
    limbs(); before(p, q => { q.poly([[cx + 6, hy - 2], [cx + 6, hy + 4], [cx + 9, hy + 2], [cx + 18, hy - 9]], ear); q.line(cx + 8, hy + 1, cx + 15, hy - 6, lit(ear, 0.68)) }); before(p, q => q.poly([[cx - 6, hy - 1], [cx - 6, hy + 4], [cx - 13, hy - 5]], ear))
    before(p, q => {
      q.poly([[cx - 7, hy - 6], [cx - 5, hy - 11], [cx + 5, hy - 11], [cx + 7, hy - 6], [cx + 7, hy], [cx + 5, hy + 5], [cx + 2, hy + 9], [cx - 2, hy + 9], [cx - 5, hy + 5], [cx - 7, hy]], flesh(cx, hy, 9, 11))
      for (const u of [-1, 1]) { const l = u < 0 ? cx - 5 : cx + 2; q.rect(l, hy - 1, 3, 2, WHITE); q.rect(l + 1, hy - 1, 2, 2, hex('#5a4fb0')); q.line(cx + u * 6 - (u > 0 ? 1 : 0), hy - 5, cx + u * 2 - (u > 0 ? 1 : 0), hy - 2, braid); q.rect(cx + (u < 0 ? -6 : 5), hy + 2, 1, 2, lo) }
      q.rect(cx, hy, 1, 3, lo); q.rect(cx - 1, hy + 3, 2, 1, lo); q.rect(cx - 2, hy + 5, 4, 1, hex('#8c3034')); q.rect(cx - 1, hy + 6, 3, 1, hex('#c75a4e'))
    })
    before(p, q => q.poly([[cx - 9, hy + 1], [cx - 9, hy - 8], [cx - 4, hy - 14], [cx + 5, hy - 14], [cx + 10, hy - 8], [cx + 9, hy], [cx + 6, hy - 6], [cx + 3, hy - 9], [cx - 3, hy - 9], [cx - 6, hy - 5]], (u, v) => ((Math.round(u + v * 0.6) + 90) % 5 < 2 ? red : braid))); crown()
  } },

  /** The cat mage on the long wall: a dark, calm face in a great cream mane that the wind takes to one side with its plaits, feathers and leaves; a gold sun for a shoulder, green beads, a belt of bronze medals, a torn black cloak, and a staff with a green stone in a ring. */
  qasaliPridemage: { w: 104, h: 84, body: 54, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 82, cx = 52, back = view === 'back', side = view === 'side', w = [0, 2, 0.5, -1.6][step % 4]
    const mane = hex('#ecd9a4'), pale = hex('#fff6da'), honey = hex('#c29a5c'), face = hex('#6b5148'), fur = hex('#57402f'), gold = hex('#e0aa35'), cream = hex('#e2d5ae'), cloak = hex('#33272a'), bronze = hex('#b5843a'), jade = hex('#3f9a5c'), pelt = hex('#4b3426')
    const lock = (at: Pt[], wide = 6, k = 0, end = 1.5) => before(p, q => tube(q, curve(at), t => Math.max(0.9, (wide + (end - wide) * t) / 2), (t, c, i) => (t > 0.86 || c < -0.45 ? honey : c > 0.25 && (i + k) % 17 > 3 ? pale : mane)))
    const staff = (x: number, top: number) => {
      before(p, q => { q.rect(x - 1, top + 16, 2, foot - top - 16, hex('#6b4a34')); q.rect(x, top + 16, 1, foot - top - 16, hex('#3f2b25')); for (const y of [28, 44, 60]) q.rect(x - 1, top + y, 2, 1, bronze) })
      before(p, q => { for (let a = 0; a < 40; a++) { const t = (a / 40) * Math.PI * 2; q.rect(x - 1 + Math.cos(t) * 5, top + 18 + Math.sin(t) * 4.5, 2, 2, Math.sin(t) < 0 ? lit(gold, 1.3) : bronze) } })
      before(p, q => { q.poly([[x, top], [x + 4, top + 9], [x + 2, top + 17], [x - 2, top + 17], [x - 4, top + 9]], u => (u < x ? hex('#8fe0a0') : jade)); q.line(x, top + 2, x, top + 15, hex('#d8ffe0')); q.rect(x - 2, top + 17, 4, 4, bronze) })
    }
    const sun = (x: number, y: number, r: number) => before(p, q => { q.ellipse(x, y, r, r * 0.92, ball(gold, x, y, r, r)); q.ellipse(x, y + r * 0.85, r * 0.9, 3, hex('#8d3f2a')); q.ellipse(x, y + 1, r * 0.34, r * 0.34, lit(gold, 1.5)); for (let i = 0; i < 9; i++) { const a = (i / 9) * Math.PI * 2 - 0.3; q.line(x + Math.cos(a) * r * 0.5, y + 1 + Math.sin(a) * r * 0.5, x + Math.cos(a) * r * 0.78, y + 1 + Math.sin(a) * r * 0.72, hex('#8a5a1e')) } })
    const torn = (at: Pt[], rag: Pt[]) => before(p, q => { const all = [...at]; rag.forEach(([x, y], i) => { const k = i % 2 ? 1 : 0.5; all.push([x + w * k, y + (i % 2 ? w * 0.5 : 0)]) }); q.poly(all, (x, y) => ((Math.round(x * 0.5 + y) + 90) % 8 < 2 ? hex('#6b3a30') : (Math.round(x * 0.5 + y) + 90) % 8 < 4 ? lit(cloak, 0.7) : cloak)) })
    const medal = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2.4, 2.4, bronze); q.rect(x - 1, y - 1, 1, 1, hex('#f5cf7a')) }
    const paw = (x: number, lift: number, t: number, toe: number) => before(p, q => { const f = foot - lift; bar(q, [x, 68], [x, f - 2], 8, lit(fur, t)); q.ellipse(x + toe * 2, f - 2, 5.5, 2.6, lit(fur, t * 1.1)); for (const u of [-3, 0, 3]) q.rect(x + toe * 2 + u, f - 1, 1, 1, lit(cream, t)) })
    const arm = (a: Pt, b: Pt, c: Pt, t: number, gilt: boolean) => before(p, q => { limb(q, [a, b, c], 9, (x, y) => lit((Math.round(x + y * 1.3) + 90) % 5 < 1 ? lit(fur, 1.3) : fur, t), 7); if (gilt) { bar(q, [b[0] + (c[0] - b[0]) * 0.1, b[1] + (c[1] - b[1]) * 0.1], [b[0] + (c[0] - b[0]) * 0.8, b[1] + (c[1] - b[1]) * 0.8], 9, (x, y) => ((Math.round(y) + 90) % 4 < 1 ? bronze : x < b[0] - 1 ? lit(gold, 1.35) : gold)) } q.ellipse(c[0], c[1], 4, 4, lit(fur, t * 1.15)) })
    const tail = (at: Pt[]) => before(p, q => rope(q, at, 4, 3, t => (t > 0.85 ? INK : fur)))
    if (side) {
      const x = 52, hx = 62, hy = 26 + d
      torn([[x - 2, 36 + d], [x - 8, 38 + d]], [[x - 24, 48], [x - 42, 52], [x - 33, 57], [x - 46, 64], [x - 31, 65], [x - 36, 75], [x - 22, 71], [x - 20, 78], [x - 8, 68], [x + 2, 64]])
      tail([[x - 6, 62 + d], [x - 17, 72], [x - 27, 72 + w], [x - 33, 64 + w * 2]]); arm([x + 5, 42 + d], [x + 11 - s * 2, 51 + d], [x + 15 - s * 3, 60 + d], 0.68, true)
      paw(x + 3 + s * 8, s > 0 ? 2 : 0, 0.7, 1); paw(x - s * 8, s < 0 ? 2 : 0, 1, 1)
      before(p, q => { q.poly([[x - 9, 40 + d], [x + 7, 38 + d], [x + 11, 47 + d], [x + 9, 56 + d], [x - 8, 56 + d]], slab(cream, x - 9, 20)); q.line(x + 8, 42 + d, x - 4, 55 + d, honey, 2) })
      before(p, q => q.poly([[x - 8, 55 + d], [x + 8, 55 + d], [x + 11 + s * 2, 73], [x + 4, 76], [x - 3, 73], [x - 11 - s * 2, 75]], (u, v) => ((Math.round(u * 1.3 + v * 0.3) + 90) % 6 < 2 ? lit(pelt, 0.65) : pelt)))
      before(p, q => { q.poly([[x + 1, 56 + d], [x + 9, 56 + d], [x + 13 + s * 2, 72], [x + 5 + s, 74]], slab(cream, x + 1, 13)); for (const v of [60, 65, 70]) medal(q, x + 8 + (v - 58) * 0.2, v) })
      before(p, q => { q.rect(x - 8, 53 + d, 18, 4, hex('#6d4a2c')); for (const u of [-5, 0, 5, 10]) medal(q, x + u, 55 + d) })
      for (const [i, t] of ([[-28, 13], [-38, 21], [-40, 33], [-31, 42]] as Pt[]).entries()) lock([[hx - 2, hy - 6 + i * 3], [hx - 14, hy - 10 + i * 5], [hx + t[0] * 0.75, t[1] + 2 - w], [hx + t[0], t[1] + w]], 8, i * 2)
      before(p, q => q.poly([[hx - 3, hy - 13], [hx + 5, hy - 12], [hx + 6, hy - 4], [hx + 5, hy + 8], [hx + 8, hy + 15], [hx + 2, hy + 22], [hx - 8, hy + 18], [hx - 15, hy + 8], [hx - 14, hy - 5]], (u, v) => { const k = (Math.round(u * 0.6 + v) + 90) % 7; return k < 2 ? honey : k > 4 ? pale : mane }))
      for (const [i, t] of ([[-24, 5], [-35, 11], [-41, 26]] as Pt[]).entries()) lock([[hx + 1, hy - 11 + i * 2], [hx - 12, hy - 13 + i * 4], [hx + t[0] * 0.75, t[1] + 1 + w], [hx + t[0], t[1] - w]], 6, i * 3)
      before(p, q => { q.poly([[hx - 3, hy - 9], [hx + 4, hy - 10], [hx + 8, hy - 4], [hx + 14, hy - 1], [hx + 15, hy + 3], [hx + 12, hy + 7], [hx + 3, hy + 8], [hx - 4, hy + 3]], ball(face, hx + 4, hy, 11, 9)); q.rect(hx + 13, hy - 1, 3, 3, INK); q.line(hx + 7, hy + 5, hx + 13, hy + 4, INK); q.rect(hx + 5, hy - 3, 4, 2, hex('#f2c14a')); q.rect(hx + 7, hy - 3, 1, 2, INK); q.line(hx + 4, hy - 5, hx + 9, hy - 3, lit(face, 0.55)); q.line(hx + 9, hy, hx + 12, hy + 1, lit(face, 1.35)) })
      before(p, q => { q.poly([[hx + 1, hy + 6], [hx + 12, hy + 7], [hx + 10, hy + 15], [hx + 6, hy + 21], [hx + 1, hy + 14]], (u, v) => ((Math.round(u * 2 + v * 0.4) + 90) % 5 < 2 ? cream : pale)) })
      before(p, q => { q.ellipse(hx - 3, hy - 10, 3.6, 4, face); q.ellipse(hx - 3, hy - 9.5, 1.8, 2.4, hex('#a8796a')) })
      before(p, q => { q.poly([[hx - 15, hy - 6], [hx - 27, hy - 13 - w], [hx - 20, hy - 7]], hex('#8a5cab')); q.ellipse(hx - 11, hy + 4, 3, 1.6, jade) })
      before(p, q => { for (let i = 0; i < 6; i++) { const x = Math.round(hx - 7 + i * 3.2), y = Math.round(hy + 15 + Math.sin(0.6 + i * 0.45) * 6); q.ellipse(x, y, 2, 2, hex('#1f6b45')); q.rect(x - 1, y - 2, 2, 2, hex('#6fd08a')) } })
      const h: Pt = [x + 35 + s, 48 + d]; staff(h[0], 4 + d); arm([x - 1, 44 + d], [x + 15 + s, 56 + d], h, 1, false); sun(x - 2, 43 + d, 8.5); return
    }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u, hx = cx + e * 2, hy = 26 + d, hold: Pt = [X(-29), 41 + d - s * 0.7]
    const cape = () => torn([[X(-8), 38 + d], [X(13), 38 + d]], [[X(30), 48], [X(46), 53], [X(36), 58], [X(48), 66], [X(34), 66], [X(38), 77], [X(24), 72], [X(20), 79], [X(8), 70], [X(-8), 66]])
    const wind = () => { for (const [i, t] of ([[26, 10], [39, 15], [45, 23], [42, 34], [33, 42]] as Pt[]).entries()) lock([[hx + e * 3, hy - 9 + i * 3.5], [hx + e * 15, hy - 12 + i * 5.5], [X(t[0] * 0.78), t[1] + 2 + w], [X(t[0]), t[1] - w * (i % 2 ? 1 : -1)]], 8, i * 2) }
    const reach = () => { staff(hold[0], 3 + d - s * 0.7); arm([X(-14), 45 + d], [X(-22), 52 + d], hold, 1, false); sun(X(-14), 42 + d, 9) }
    const walk = () => { for (const u of [-1, 1]) paw(cx + u * 7, u * s > 0 ? 3 : 0, u * e > 0 ? 0.8 : 1, 0) }
    const robe = () => before(p, q => q.poly([[cx - 11, 55 + d], [cx + 11, 55 + d], [cx + 14 + w * 0.4, 74], [cx + 8, 77], [cx + 3, 74], [cx - 4, 77], [cx - 9, 74], [cx - 14 + w * 0.4, 76]], (u, v) => ((Math.round(u * 1.3 + v * 0.3) + 90) % 6 < 2 ? lit(pelt, 0.65) : pelt)))
    const chest = () => before(p, q => q.poly([[cx - 15, 41 + d], [cx - 7, 37 + d], [cx + 7, 37 + d], [cx + 15, 41 + d], [cx + 12, 56 + d], [cx - 12, 56 + d]], slab(cream, cx - 14, 28)))
    const belt = () => before(p, q => { q.rect(cx - 12, 53 + d, 24, 4, hex('#6d4a2c')); for (const u of [-10, -5, 0, 5, 10]) medal(q, cx + u, 55 + d) })
    if (back) {
      reach(); walk(); robe(); chest(); belt(); arm([X(15), 44 + d], [X(20), 53 + d], [X(19), 62 + d + s], 0.8, true); cape(); tail([[cx, 62 + d], [X(-8), 70], [X(-20), 73 + w], [X(-27), 65 + w * 1.5]]); sun(X(-14), 42 + d, 9); wind()
      before(p, q => { for (const u of [-1, 1]) q.ellipse(hx + u * 9, hy - 11, 3.6, 4, face) })
      before(p, q => q.poly([[hx - 5, hy - 14], [hx + 5, hy - 14], [hx + 13, hy - 6], [hx + 15, hy + 6], [hx + 9, hy + 19], [hx + 2, hy + 23], [hx - 7, hy + 20], [hx - 14, hy + 8], [hx - 13, hy - 6]], (u, v) => { const k = (Math.round(u * 1.2 + v * 0.35 * -e) + 90) % 7; return k < 2 ? honey : k > 4 ? pale : mane }))
      for (const [i, u] of [-5, 2, 8].entries()) lock([[hx + e * (u - 3), hy - 8], [hx + e * u, hy + 4], [hx + e * (u + 6), hy + 14], [hx + e * (u + 15) + w, hy + 20 - i * 2]], 6, i * 3)
      before(p, q => { q.poly([[X(12), hy - 2], [X(27), hy - 8 - w], [X(20), hy]], hex('#8a5cab')); q.ellipse(X(-4), hy + 5, 3, 1.6, jade); q.ellipse(X(9), hy + 11, 3, 1.6, jade) }); return
    }
    cape(); tail([[cx - 6, 64 + d], [cx - 17, 74], [cx - 27, 72 + w], [cx - 24, 62 + w * 1.5]]); walk(); robe(); chest()
    before(p, q => { q.poly([[cx - 5, 56 + d], [cx + 8, 56 + d], [cx + 11 + w * 0.5, 76], [cx + 4 + w * 0.5, 73], [cx - 2, 76]], (u, v) => ((Math.round(u - v * 0.2) + 90) % 6 < 1 ? honey : u < cx ? lit(cream, 1.3) : cream)); for (const v of [61, 66, 71]) { medal(q, cx - 2 + (v - 61) * 0.1, v); medal(q, cx + 7 + (v - 61) * 0.15, v) } })
    before(p, q => { q.poly([[cx - 11, 40 + d], [cx - 5, 39 + d], [cx + 12, 52 + d], [cx + 6, 54 + d]], hex('#b08a58')); for (let i = 0; i < 3; i++) q.rect(cx - 5 + i * 4, 42 + i * 3 + d, 2, 1, INK) }); belt()
    arm([cx + 15, 44 + d], [cx + 20, 53 + d], [cx + 19, 62 + d + s], 0.85, true); wind()
    before(p, q => { for (const u of [-1, 1]) { q.ellipse(hx + u * 9, hy - 11, 4, 4.4, face); q.ellipse(hx + u * 9, hy - 10.5, 2, 2.6, hex('#a8796a')) } })
    before(p, q => q.poly([[hx - 6, hy - 14], [hx + 6, hy - 14], [hx + 13, hy - 6], [hx + 16, hy + 6], [hx + 11, hy + 17], [hx + 3, hy + 24], [hx - 7, hy + 20], [hx - 14, hy + 8], [hx - 13, hy - 6]], (u, v) => { const k = (Math.round(Math.hypot(u - hx, (v - hy) * 0.7) * 0.3 + Math.atan2(v - hy, u - hx) * 9) + 90) % 7; return k < 2 ? honey : k > 4 ? pale : mane }))
    reach()
    before(p, q => {
      q.poly([[hx - 7, hy - 8], [hx - 4, hy - 11], [hx + 4, hy - 11], [hx + 7, hy - 8], [hx + 8, hy - 1], [hx + 6, hy + 7], [hx - 6, hy + 7], [hx - 8, hy - 1]], ball(face, hx, hy - 1, 9, 11)); q.ellipse(hx, hy + 4, 5.5, 4, lit(face, 1.25)); q.poly([[hx - 2, hy - 8], [hx + 2, hy - 8], [hx + 2, hy + 1], [hx - 2, hy + 1]], lit(face, 1.3))
      q.poly([[hx - 3, hy], [hx + 3, hy], [hx, hy + 4]], INK); q.line(hx, hy + 3, hx, hy + 5, INK); q.line(hx - 4, hy + 6, hx, hy + 5, INK); q.line(hx, hy + 5, hx + 3, hy + 6, INK)
      for (const u of [-1, 1]) { const l = u < 0 ? hx - 7 : hx + 3; q.rect(l, hy - 3, 4, 2, hex('#f2c14a')); q.rect(l + 1 + (u < 0 ? 1 : 0), hy - 3, 1, 2, INK); q.rect(l, hy - 4, 4, 1, lit(face, 0.45)); q.rect(u < 0 ? l : l + 3, hy - 3, 1, 1, lit(face, 0.45)); q.line(hx + u * 7, hy - 7, hx + u * 2, hy - 5, lit(face, 0.62)) }
    })
    before(p, q => q.poly([[hx - 6, hy + 7], [hx + 6, hy + 7], [hx + 7, hy + 14], [hx + 3, hy + 20], [hx + 1, hy + 16], [hx - 2, hy + 21], [hx - 7, hy + 14]], (u, v) => ((Math.round(u * 1.6 + v * 0.3) + 90) % 5 < 2 ? cream : pale)))
    before(p, q => { q.poly([[hx + 10, hy - 9], [hx + 26, hy - 15 - w], [hx + 19, hy - 8]], hex('#8a5cab')); q.ellipse(hx - 9, hy - 7, 3, 1.6, jade); q.ellipse(hx + 13, hy + 2, 3, 1.6, jade) })
    before(p, q => { for (let i = 0; i < 10; i++) { const t = (i / 9) * Math.PI, x = Math.round(hx - Math.cos(t) * 13), y = Math.round(hy + 14 + Math.sin(t) * 10); q.ellipse(x, y, 2, 2, hex('#1f6b45')); q.rect(x - 1, y - 2, 2, 2, hex('#6fd08a')) } })
  } },

  /** The assassin that is a battlefield walking: a small grinning gold skull under a crown of thorns, one huge horn swept back, a body of sticks, ribs and other men's skulls, a fist of white-hot fire, and in place of the other arm a rack of great black blades. */
  thraximundar: { w: 120, h: 100, body: 42, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 98, cx = 60, back = view === 'back', side = view === 'side', w = [0, 1.2, 0, -1.2][step % 4]
    const black = hex('#2b2522'), dark = hex('#3d3027'), rust = hex('#8a4a2a'), horn = hex('#6e3528'), bone = hex('#d8c48e'), moss = hex('#b9bb78'), gold = hex('#e0b040'), wood = hex('#6b4a30')
    // A heap of sticks, straps and splinters, thrown together the same way each time.
    const heap = (x: number, y: number, t = 1): Fill => (u, v) => { const a = u - x + 300, b = v - y + 300, g = a * 0.55 + b, band = Math.floor(g / 4), long = Math.floor((a - b * 0.55 + chance(band, 1) * 14) / 13), k = chance(band, long); return lit(g - band * 4 < 1.1 ? black : k < 0.2 ? rust : k < 0.34 ? hex('#a87442') : k < 0.6 ? wood : dark, t) }
    const skull = (q: Pixels, x: number, y: number, t = 1) => { q.ellipse(x, y, 3.6, 3.4, lit(bone, t)); q.rect(x - 2, y + 2, 4, 3, lit(bone, t * 0.85)); q.rect(x - 2, y, 2, 2, INK); q.rect(x + 1, y, 2, 2, INK); q.rect(x, y + 3, 1, 2, INK) }
    const great = (at: Pt[], t = 1) => before(p, q => { const c = curve(at, 20); tube(q, c, u => Math.max(0.7, 4.6 * (1 - u * 0.86)), (_u, k, i) => lit(k > 0.35 ? hex('#b0603c') : k < -0.3 ? hex('#3a1f1e') : i % 9 < 2 ? hex('#4a2622') : horn, t)); for (let i = 8; i < c.length - 10; i += 11) { const a = c[i], b = c[i + 3], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = (i / 11) % 2 < 1 ? 1 : -1, r = 4.4 * (1 - (i / c.length) * 0.86), n: Pt = [(-(b[1] - a[1]) / l) * u, ((b[0] - a[0]) / l) * u]; bar(q, [a[0] + n[0] * r * 0.6, a[1] + n[1] * r * 0.6], [a[0] + n[0] * (r + 5), a[1] + n[1] * (r + 5) - 1], 3, dark, 0.8) } })
    const thorns = (at: [Pt, Pt][], wide = 4, t = 1) => { for (const [a, b] of at) before(p, q => shard(q, a, b, wide, lit(black, t), lit(rust, t))) }
    const blades = (at: [Pt, Pt][], t = 1) => { for (const [a, b] of at) before(p, q => shard(q, a, b, 9, lit(black, t), lit(moss, t))) }
    const leg = (x: number, x1: number, lift: number, t: number, toe: number) => { const f = foot - lift; before(p, q => { limb(q, [[x, 66 + d], [(x + x1) / 2 + toe * 3, 78 + d], [x1, f - 5]], 15, heap(x1, f, t), 10); for (const v of [73, 86]) bar(q, [x1 - 6, v + d], [x1 + 6, v + 2 + d], 2, lit(hex('#a87442'), t)) }); before(p, q => { for (const u of [-5, 0, 5]) q.poly([[x1 + u - 3, f - 6], [x1 + u + 3, f - 6], [x1 + u * 1.3 + toe * 3, f + 1]], lit(u ? dark : rust, t)) }); thorns([[[x + toe * 3, 77 + d], [x + toe * 13, 70 + d]]], 5, t) }
    const ribs = (q: Pixels, x: number, u: number) => { for (let i = 0; i < 4; i++) { const c = curve([[x, 47 + i * 5 + d], [x + u * 7, 46 + i * 5 + d], [x + u * 11 - u * i, 51 + i * 5 + d]], 8); for (const [a, b] of c) q.rect(a, b, 1, 2, i % 2 ? bone : lit(bone, 0.78)) } }
    const fist = (h: Pt, a: Pt, b: Pt, t = 1) => { before(p, q => limb(q, [a, b, h], 12, heap(b[0], b[1], t), 9)); thorns([[[b[0], b[1] - 2], [b[0] - (h[0] - b[0]) * 0.3 - 3, b[1] - 14]], [[b[0], b[1] + 3], [b[0] - 4, b[1] + 15]]], 4, t); before(p, q => { q.ellipse(h[0], h[1], 7.5, 7, hex('#e0662a')); for (const u of [-5, 0, 5]) q.rect(h[0] + u - 1, h[1] - 7, 3, 5, hex('#7a3520')) }) }
    if (side) {
      const x = 56, hx = 78, hy = 29 + d
      blades([[[x - 4, 42 + d], [x - 51, 50 + d + w]], [[x - 4, 44 + d], [x - 52, 65 + d - w]], [[x - 3, 46 + d], [x - 44, 79 + w]], [[x - 2, 47 + d], [x - 32, 90 - w]], [[x, 48 + d], [x - 19, 95 + w * 0.5]]], 0.9)
      leg(x + 5, x + 9 + s * 9, s > 0 ? 3 : 0, 0.68, 1); leg(x - 3, x - 5 - s * 9, s < 0 ? 3 : 0, 1, 1)
      thorns([[[x - 8, 44 + d], [x - 30, 27 + d]], [[x - 4, 38 + d], [x - 18, 16 + d]], [[x - 12, 54 + d], [x - 34, 46 + d]], [[x - 10, 62 + d], [x - 27, 66 + d]]], 7)
      before(p, q => q.poly([[x - 15, 48 + d], [x - 6, 35 + d], [x + 8, 30 + d], [x + 20, 35 + d], [x + 22, 46 + d], [x + 15, 58 + d], [x + 11, 72 + d], [x - 9, 72 + d], [x - 15, 62 + d]], heap(x, 50 + d)))
      before(p, q => { ribs(q, x + 6, 1); skull(q, x + 13, 65 + d) }); before(p, q => skull(q, x + 2, 69 + d))
      great([[hx - 5, hy - 5], [hx - 18, hy - 8], [hx - 34, hy - 13], [hx - 52, hy - 27]])
      thorns([[[hx - 2, hy - 5], [hx - 9, hy - 25]], [[hx + 2, hy - 7], [hx + 1, hy - 27]], [[hx - 6, hy + 2], [hx - 20, hy + 5]], [[hx + 4, hy - 6], [hx + 12, hy - 19]]], 5)
      before(p, q => { q.poly([[hx - 9, hy - 3], [hx - 3, hy - 9], [hx + 5, hy - 8], [hx + 12, hy - 1], [hx + 14, hy + 4], [hx + 11, hy + 9], [hx + 1, hy + 10], [hx - 8, hy + 6]], dark); q.poly([[hx, hy - 6], [hx + 6, hy - 5], [hx + 12, hy + 1], [hx + 13, hy + 4], [hx + 2, hy + 4]], ball(gold, hx + 6, hy - 1, 7, 6)); q.ellipse(hx + 7, hy - 0.5, 2.6, 2.2, INK); q.rect(hx + 7, hy - 1, 2, 1, hex('#fff2a0')); q.poly([[hx, hy - 7], [hx + 5, hy - 6], [hx + 11, hy - 1], [hx + 8, hy - 2], [hx + 2, hy - 3]], dark); q.rect(hx + 2, hy + 4, 11, 4, INK); for (let i = 0; i < 4; i++) { q.rect(hx + 3 + i * 3, hy + 4, 2, 2, bone); q.rect(hx + 3 + i * 3, hy + 7, 2, 1, bone) } })
      fist([x + 42 + s * 2, 50 + d - w], [x + 3, 43 + d], [x + 21 + s, 57 + d], 1); before(p, q => q.ellipse(x + 1, 42 + d, 9, 8, heap(x + 1, 42 + d))); thorns([[[x - 1, 38 + d], [x - 9, 23 + d]], [[x + 4, 37 + d], [x + 5, 23 + d]]], 5); return
    }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u, hx = X(-7), hy = 28 + d
    const spines = () => thorns([[[X(-12), 42 + d], [X(-29), 27 + d]], [[X(10), 38 + d], [X(20), 17 + d]], [[X(16), 42 + d], [X(34), 27 + d]], [[X(-14), 60 + d], [X(-27), 68 + d]]], 7)
    const rack = () => {
      blades([[[X(18), 42 + d], [X(52), 33 + d + w]], [[X(18), 44 + d], [X(55), 52 + d - w]], [[X(18), 45 + d], [X(54), 70 + d + w]], [[X(18), 46 + d], [X(50), 85 + d - w]], [[X(17), 46 + d], [X(39), 94 + w * 0.5]], [[X(16), 46 + d], [X(27), 92 - w]]])
      before(p, q => q.ellipse(X(18), 43 + d, 9, 8, heap(X(18), 43 + d))); thorns([[[X(16), 40 + d], [X(13), 24 + d]], [[X(22), 40 + d], [X(28), 26 + d]]], 5)
    }
    const fire = () => fist([X(-36), 48 + d - s], [X(-15), 43 + d], [X(-26), 55 + d])
    const trunk = () => before(p, q => q.poly([[cx - 20, 42 + d], [cx - 9, 35 + d], [cx + 10, 34 + d], [cx + 21, 41 + d], [cx + 18, 54 + d], [cx + 13, 72 + d], [cx - 13, 72 + d], [cx - 18, 54 + d]], heap(cx, 50 + d)))
    const walk = () => { for (const u of [-1, 1]) leg(cx + u * 9, cx + u * 15, u * s > 0 ? 4 : 0, u * e > 0 ? 0.82 : 1, u) }
    const horns = () => { great([[hx + e * 5, hy - 4], [hx + e * 17, hy - 4], [hx + e * 32, hy - 10], [hx + e * 47, hy - 25]]); thorns([[[hx + e * 4, hy - 6], [hx + e * 13, hy - 19]], [[hx - e * 5, hy - 5], [hx - e * 13, hy - 21]], [[hx, hy - 7], [hx - e * 2, hy - 25]], [[hx - e * 6, hy - 4], [hx - e * 21, hy - 13]], [[hx - e * 7, hy + 1], [hx - e * 22, hy - 1]], [[hx - e * 6, hy + 5], [hx - e * 17, hy + 11]]], 5) }
    if (back) {
      fire(); rack(); walk(); trunk(); before(p, q => { for (let i = 0; i < 6; i++) { q.rect(cx - 2, 39 + i * 6 + d, 4, 4, i % 2 ? bone : lit(bone, 0.8)); bar(q, [cx - 3, 41 + i * 6 + d], [cx - 12 + i, 44 + i * 6 + d], 2, lit(bone, 0.7), 1); bar(q, [cx + 3, 41 + i * 6 + d], [cx + 12 - i, 44 + i * 6 + d], 2, lit(bone, 0.6), 1) } }); spines(); thorns([[[cx - 8, 46 + d], [cx - 15, 32 + d]], [[cx + 7, 50 + d], [cx + 15, 34 + d]]], 6); before(p, q => q.ellipse(X(18), 43 + d, 9, 8, heap(X(18), 43 + d))); horns(); before(p, q => { q.ellipse(hx, hy, 9, 9.5, heap(hx, hy)); q.rect(hx - 1, hy - 5, 2, 12, rust) }); return
    }
    spines(); walk(); trunk(); before(p, q => { q.rect(cx - 1, 46 + d, 3, 21, lit(bone, 0.7)); ribs(q, cx - 1, -1); ribs(q, cx + 1, 1) })
    before(p, q => { skull(q, cx - 9, 70 + d); skull(q, cx + 9, 70 + d, 0.9) }); before(p, q => skull(q, cx, 72 + d)); rack(); fire(); horns()
    before(p, q => {
      q.poly([[hx - 9, hy - 4], [hx - 5, hy - 10], [hx + 5, hy - 10], [hx + 9, hy - 4], [hx + 9, hy + 5], [hx + 5, hy + 11], [hx - 5, hy + 11], [hx - 9, hy + 5]], dark)
      q.poly([[hx - 7, hy - 4], [hx - 3, hy - 7], [hx + 4, hy - 7], [hx + 8, hy - 4], [hx + 7, hy + 3], [hx - 6, hy + 3]], ball(gold, hx, hy - 2, 8, 6)); for (const u of [-4, 4]) { q.ellipse(hx + u + 0.5, hy - 1, 2.8, 2.4, INK); q.rect(hx + u, hy - 1, 2, 1, hex('#fff2a0')); q.poly([[hx + u * 2, hy - 7], [hx + u * 2, hy - 3], [hx + u * 0.3, hy - 1], [hx + u * 0.3, hy - 4]], dark) } q.rect(hx, hy + 1, 1, 2, INK)
      q.rect(hx - 7, hy + 4, 15, 5, INK); for (let i = 0; i < 5; i++) { const m = hx - 5.5 + i * 3; q.poly([[m - 1.2, hy + 4], [m + 1.2, hy + 4], [m, hy + 7 + (i % 2)]], bone); q.poly([[m + 0.4, hy + 9], [m + 2.6, hy + 9], [m + 1.5, hy + 6]], gold) }
    })
  }, spark(p, view, step) {
    // The fire in its fist, with faces in it, and the smoke of it drawn out behind.
    const s = legs(step), d = sink(step), side = view === 'side', e = view === 'back' ? -1 : 1, w = [0, 1.2, 0, -1.2][step % 4], [x, y]: Pt = side ? [98 + s * 2, 50 + d - w] : [60 - e * 36, 48 + d - s], dir = side ? 0.35 : -e * 0.45
    for (const [f, r, h] of [[hex('#c8441c'), 9, 27], [hex('#ff8a2c'), 7, 20], [hex('#ffc84a'), 5, 12]] as [RGB, number, number][]) { for (let i = -2; i <= 2; i++) { const t = h * (0.62 + 0.38 * Math.abs(Math.sin(i * 1.9 + step * 1.57 + 1))) * (1 - Math.abs(i) * 0.14), bx = x + i * r * 0.4; p.poly([[bx - r * 0.42, y + 2], [bx + r * 0.42, y + 2], [bx + dir * t * 0.5 + r * 0.15, y - t * 0.55], [Math.min(116, Math.max(3, bx + dir * t + Math.sin(i + step * 1.57) * 2)), y - t]], f) } p.ellipse(x, y + 1, r, r * 0.9, f) }
    for (const [u, v] of [[-3, -2], [2, -3], [0, 2], [4, 1], [-4, 3]]) p.rect(x + u - 1 + (step % 2), y + v, 2, 2, hex('#fffbe0'))
  } },

  /** What stands up out of the clouds over Naya: a stooping gray giant all hair, arms to its knees, a small dark head with two embers for eyes and two long horns, and mist about its legs that never lets you see its feet. */
  uril: { w: 104, h: 108, body: 38, glow: 0.06, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 105, cx = 52, back = view === 'back', side = view === 'side', w = [0, 1, 0, -1][step % 4]
    const gray = hex('#6f747c'), pale = hex('#a9aeb2'), slate = hex('#454b57'), night = hex('#272b36'), horn = hex('#8b8378')
    /** Long hair hanging down, lit from the left and darker the lower it is. */
    const shag = (x: number, rx: number, top: number, tall: number, t = 1): Fill => (u, v) => { const a = Math.round(u - x), b = Math.floor((v - top + chance(a, 3) * 7) / 7), k = ((u - x) / rx) * 0.45 + ((v - top) / tall) * 1.05 - 0.45 + (chance(a, b) - 0.5) * 0.75; return lit(k < -0.42 ? pale : k < 0.12 ? gray : k < 0.62 ? slate : night, t) }
    /** Ends of hair along an edge. */
    const fringe = (q: Pixels, at: Pt[], dx: number, dy: number, f: Fill) => { const c = curve(at, 5); c.forEach(([x, y], i) => { const k = 0.6 + chance(i, 7) * 0.8; q.poly([[x - 2, y - 1], [x + 2, y - 1], [x + dx * k, y + dy * k]], f) }) }
    const prong = (at: Pt[], t = 1) => before(p, q => tube(q, curve(at, 20), u => Math.max(0.7, 3.4 * (1 - u * 0.8)), (u, k, i) => lit(u > 0.82 ? hex('#d8d0bc') : i % 8 < 2 ? lit(horn, 0.62) : k > 0.3 ? hex('#c0b8a8') : k < -0.3 ? hex('#4e4a4c') : horn, t)))
    const leg = (x: number, x1: number, lift: number, t: number) => before(p, q => { const f = shag(x, 9, 48, 42, t); limb(q, [[x, 66 + d], [(x + x1) / 2 + (side ? 2 : 0), 82 + d], [x1, foot - 6 - lift]], 18, f, 13); fringe(q, [[x - 7, 76 + d], [x1 - 6, 94]], -3, 4, f); fringe(q, [[x + 7, 76 + d], [x1 + 6, 94]], 3, 4, f); q.rect(x1 - 7, foot - 5 - lift, 14, 5, lit(night, t)) })
    const arm = (a: Pt, b: Pt, c: Pt, t: number, out: number) => before(p, q => {
      const f = shag(a[0], 9, a[1] - 7, 58, t)
      for (const u of [-3.5, 0, 3.5]) q.poly([[c[0] + u - 2, c[1] + 2], [c[0] + u + 2, c[1] + 2], [c[0] + u * 1.2 - out * 2, c[1] + 12 - Math.abs(u) * 0.6]], lit(slate, t))
      limb(q, [a, b, c], 16, f, 10); fringe(q, [[a[0] + out * 6, a[1]], [b[0] + out * 6, b[1]], [c[0] + out * 4, c[1] - 3]], out * 3.5, 5, f); fringe(q, [[b[0] - out * 5, b[1]], [c[0] - out * 4, c[1] - 3]], -out * 3, 5, f)
    })
    if (side) {
      const x = 46, hx = 66, hy = 26 + d
      arm([x + 9, 40 + d], [x + 17 - s * 4, 59 + d], [x + 20 - s * 7, 74 + d], 0.66, 1); leg(x + 4, x + 7 + s * 9, s > 0 ? 3 : 0, 0.66)
      prong([[hx - 2, hy - 8], [hx + 6, hy - 9], [hx + 11, hy - 14], [hx + 11, hy - 23]], 0.8)
      leg(x - 4, x - 5 - s * 9, s < 0 ? 3 : 0, 0.95)
      before(p, q => { const f = shag(x - 2, 24, 14 + d, 66); q.poly(curve([[x - 15, 70 + d], [x - 19, 52 + d], [x - 20, 36 + d], [x - 12, 20 + d], [x + 3, 12 + d], [x + 17, 16 + d], [x + 23, 27 + d], [x + 19, 42 + d], [x + 14, 56 + d], [x + 14, 72 + d]]), f); fringe(q, [[x - 16, 66 + d], [x - 19, 48 + d], [x - 19, 34 + d], [x - 11, 20 + d]], -4, 4, f); fringe(q, [[x - 13, 70 + d], [x + 13, 70 + d]], 0, 7, f) })
      before(p, q => { const f = shag(hx - 4, 16, 10 + d, 26); q.poly([[hx - 13, hy - 9], [hx - 4, hy - 14], [hx + 5, hy - 11], [hx + 9, hy - 5], [hx + 13, hy + 2], [hx + 12, hy + 8], [hx + 6, hy + 12], [hx - 4, hy + 12], [hx - 12, hy + 5]], f); q.poly([[hx + 2, hy - 5], [hx + 9, hy - 5], [hx + 13, hy + 2], [hx + 12, hy + 8], [hx + 6, hy + 11], [hx + 2, hy + 5]], night); q.rect(hx + 11, hy + 2, 2, 2, INK); q.line(hx + 7, hy + 7, hx + 12, hy + 6, slate); fringe(q, [[hx - 6, hy + 11], [hx + 7, hy + 11]], 0, 7, f) })
      prong([[hx - 1, hy - 5], [hx + 10, hy - 6], [hx + 22, hy - 8], [hx + 33, hy - 16]])
      arm([x - 3, 40 + d], [x - 1 + s * 4, 60 + d], [x + 5 + s * 7, 74 + d], 1, -1); return
    }
    const e = back ? -1 : 1, hx = cx, hy = 31 + d
    for (const u of [-1, 1]) leg(cx + u * 10, cx + u * 14, u * s > 0 ? 4 : 0, u * e > 0 ? 0.78 : 0.92)
    const arms = () => { for (const u of [-1, 1]) arm([cx + u * 23, 38 + d], [cx + u * 31, 55 + d - u * s], [cx + u * 29, 73 + d - u * s * 3], u > 0 ? 0.86 : 1, u) }
    const hulk = () => before(p, q => { const f = shag(cx, 30, 14 + d, 66); q.poly(curve([[cx - 15, 72 + d], [cx - 21, 54 + d], [cx - 28, 38 + d], [cx - 22, 23 + d], [cx - 9, 14 + d], [cx + 9, 14 + d], [cx + 22, 23 + d], [cx + 28, 38 + d], [cx + 21, 54 + d], [cx + 15, 72 + d]]), f); fringe(q, [[cx - 14, 71 + d], [cx + 14, 71 + d]], 0, 7, f); for (const u of [-1, 1]) fringe(q, [[cx + u * 27, 34 + d], [cx + u * 21, 22 + d], [cx + u * 9, 15 + d]], u * 4, 2, f) })
    const prongs = () => { for (const u of [-1, 1]) prong([[hx + u * 6, hy - 7], [hx + u * 16, hy - 7], [hx + u * 27, hy - 13], [hx + u * (31 + w * 0.3), hy - 26]], u * e > 0 ? 0.88 : 1) }
    if (back) { prongs(); hulk(); for (let r = 0; r < 4; r++) for (let i = 0; i < 6; i++) { const x = cx - 18 + i * 7 + (r % 2) * 3 - r * 0.5, y = 28 + r * 10 + d + chance(i, r) * 5; p.poly([[x - 2, y], [x + 2, y - 1], [x + 1, y + 8]], r < 1 ? gray : r < 3 ? slate : night); p.line(x - 2, y, x + 1, y + 7, r < 2 ? pale : gray) } arms(); return }
    hulk(); arms(); prongs()
    before(p, q => {
      const f = shag(hx, 14, hy - 15, 30); q.poly([[hx - 11, hy - 5], [hx - 7, hy - 13], [hx + 7, hy - 13], [hx + 11, hy - 5], [hx + 10, hy + 6], [hx + 5, hy + 13], [hx - 5, hy + 13], [hx - 10, hy + 6]], f); fringe(q, [[hx - 9, hy + 7], [hx, hy + 13], [hx + 9, hy + 7]], 0, 8, f)
      q.poly([[hx - 8, hy - 4], [hx, hy - 1], [hx + 8, hy - 4], [hx + 6, hy + 7], [hx + 3, hy + 11], [hx - 3, hy + 11], [hx - 6, hy + 7]], night); q.rect(hx - 2, hy + 5, 4, 2, INK); q.line(hx - 3, hy + 9, hx + 2, hy + 9, slate); fringe(q, [[hx - 9, hy - 9], [hx, hy - 7], [hx + 9, hy - 9]], 0, 5, f)
    })
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 2, 3, 1][step % 4]
    if (view === 'side') { p.rect(72, 24 + d, 3, 2, hex('#ff8a2c')); p.rect(73, 24 + d, 1, 1, hex('#fff0a0')) }
    if (view === 'front') for (const u of [-6, 3]) { p.rect(52 + u, 30 + d, 3, 2, hex('#ff8a2c')); p.rect(53 + u, 30 + d, 1, 1, hex('#fff0a0')) }
    // The clouds it wades through, piled up and drifting.
    for (const [f, lift, r] of [[hex('#6d7b8c'), 9, 9], [hex('#93a2b0'), 5, 8], [hex('#bfcad2'), 0, 6]] as [RGB, number, number][]) for (let i = 0; i < 9; i++) {
      const x = 12 + i * 10 + Math.sin(i * 2.1 + lift) * 3 + (lift === 5 ? -w : w) * 0.8, y = 104 - lift - chance(i, lift) * 6 + Math.abs(i - 4) * 0.9 + (i % 2 ? s * 0.6 : 0), k = r * (0.75 + chance(i, lift + 1) * 0.45)
      for (let v = Math.floor(y - k * 0.75); v <= 106 - Math.max(0, Math.abs(x - 52) - 34) * 0.5; v++) for (let u = Math.floor(x - k); u <= x + k; u++) { const q = Math.hypot((u - x) / k, (Math.min(v, y) - y) / (k * 0.75)); if (u > 1 && u < 102 && v <= 106 - Math.max(0, Math.abs(u - 52) - 40) * 0.7 && (q < 0.82 || (q < 1 && (u + v) % 2 === 0))) p.set(u, v, f) }
    }
  } },

  /** The snake that learns: thick bottle-green coils with the sun in patches on them, a neck reared out of the top, jaws thrown open on two long fangs, and a stone of blue light on its brow. */
  lorescaleCoatl: { w: 96, h: 76, body: 42, glow: 0.05, paint(p, view, step) {
    const d = [0, 1, 2, 1][step % 4], back = view === 'back', side = view === 'side', w = [0, 1.5, 0, -1.5][step % 4]
    const green = hex('#2f8a45'), sunlit = hex('#a8d84e'), deep = hex('#1b5a3c'), night = hex('#123a33'), maw = hex('#c9742e'), flesh = hex('#f0b45a')
    /** Scales: patches of sun along the back, which travel as it slithers. */
    const scales = (len: number, t = 1, by = 0) => (u: number, k: number): RGB => { const a = u * len + by + step * 2.25, sun = ((a % 9) + 9) % 9, row = (Math.floor(a * 0.7) + Math.round(k * 4) + 40) % 2; return lit(k > 0.72 ? (sun < 5 ? sunlit : green) : k > 0.25 ? (sun < 4 ? hex('#6cb84a') : row ? green : lit(green, 0.86)) : k > -0.3 ? (row ? deep : hex('#23704a')) : night, t) }
    const loop = (x: number, y: number, rx: number, ry: number, from: number, to: number) => Array.from({ length: 150 }, (_, i): Pt => { const a = from + ((to - from) * i) / 149; return [x + Math.cos(a) * rx, y + Math.sin(a) * ry] })
    const coil = (x: number, y: number, rx: number, ry: number, r: number, by: number) => { before(p, q => tube(q, loop(x, y, rx, ry, Math.PI, Math.PI * 2), () => r * 0.9, scales(rx * 2.4, 0.7, by))); before(p, q => { const c = loop(x, y, rx, ry, 0, Math.PI); tube(q, c, () => r, scales(rx * 2.4, 1, by)) }) }
    const tip = (at: Pt[]) => before(p, q => tube(q, curve(at, 20), t => Math.max(0.8, 5 * (1 - t * 0.9)), scales(30)))
    const fang = (q: Pixels, x: number, y: number, long: number, lean: number) => q.poly([[x - 1.6, y], [x + 1.6, y], [x + 0.6 + lean, y + long]], hex('#fff3d0'))
    if (side) {
      const hx = 70 + w, hy = 23 + d
      tip([[24, 64], [12, 66], [5, 61 - w], [6, 53 - w * 2]])
      coil(39, 63, 24, 4, 8, 0); coil(38, 51 + d * 0.3, 20, 4, 7.5, 4)
      before(p, q => tube(q, curve([[20, 46 + d * 0.3], [17, 36 + d * 0.5], [25, 27 + d * 0.7], [39, 25 + d], [49, 32 + d], [47, 44]], 26), () => 7.4, scales(46, 0.94, 2)))
      before(p, q => tube(q, curve([[24, 31 + d * 0.5], [33, 17 + d], [46, 13 + d], [56, 18 + d], [hx - 5, hy]], 28), t => 7.6 - t * 0.6, scales(42, 1, 5)))
      // The lower jaw, hanging; then the inside of it all; then the upper one.
      before(p, q => { q.poly([[hx - 9, hy], [hx - 2, hy + 1], [hx + 4, hy + 10], [hx + 13, hy + 21 + d * 0.5], [hx + 11, hy + 24 + d * 0.5], [hx + 5, hy + 23], [hx - 4, hy + 14], [hx - 10, hy + 7]], (x, y) => (x - hx < (y - hy) * 0.45 - 4 ? night : deep)) })
      before(p, q => { q.poly([[hx - 3, hy + 2], [hx + 17, hy], [hx + 7, hy + 8], [hx + 13, hy + 20 + d * 0.5], [hx + 8, hy + 19], [hx, hy + 11]], (x, y) => (Math.hypot(x - hx - 1, y - hy - 6) < 6 ? hex('#6e2a1e') : (x + y) % 5 < 1 ? flesh : maw)); fang(q, hx + 9, hy + 18 + d * 0.5, -6, 1) })
      before(p, q => { const c = curve([[hx + 3, hy + 9], [hx + 9, hy + 12], [hx + 15 + w, hy + 16], [hx + 18 + w, hy + 23]], 12); for (const [x, y] of c) q.rect(x, y, 1, 1, hex('#b02a3a')); if (step % 2) q.line(hx + 16 + w, hy + 18, hx + 21 + w, hy + 20, hex('#b02a3a')) })
      before(p, q => { q.poly([[hx - 11, hy - 4], [hx - 5, hy - 9], [hx + 5, hy - 10], [hx + 15, hy - 7], [hx + 22, hy - 2], [hx + 22, hy + 3], [hx + 18, hy + 3], [hx + 8, hy + 1], [hx - 2, hy + 4], [hx - 9, hy + 4]], (x, y) => { const k = y - hy + (x - hx) * -0.25; return k < -7.5 ? sunlit : k < -4 ? hex('#6cb84a') : (x + y * 2 + 200) % 5 < 1 ? deep : green }); q.line(hx - 1, hy + 3, hx + 18, hy + 3, flesh); q.rect(hx + 19, hy - 2, 1, 1, INK) })
      before(p, q => { fang(q, hx + 19, hy + 2, 10, -2); fang(q, hx + 11, hy + 2, 7, -1) })
      before(p, q => { q.ellipse(hx + 3, hy - 3, 2.4, 2.2, hex('#ffe45a')); q.rect(hx + 3, hy - 4, 1, 3, INK); q.line(hx, hy - 6, hx + 6, hy - 4, night) }); return
    }
    const cx = 48, e = back ? -1 : 1, X = (u: number) => cx + e * u, hx = X(w * 0.8), hy = 21 + d
    tip([[X(-20), 65], [X(-32), 67], [X(-40), 62 - w], [X(-38), 54 - w * 2]])
    coil(cx, 62, 25, 5, 8.5, 0)
    const neck = () => before(p, q => { tube(q, curve([[X(15), 50], [X(19), 40 + d * 0.5], [X(10), 32 + d], [hx, hy + 2]], 26), () => 7.4, scales(40, 0.95, 3)) })
    if (!back) neck(); coil(cx, 50 + d * 0.3, 19, 4.5, 7.5, 4); if (back) neck()
    if (back) { before(p, q => { q.poly([[hx - 7, hy + 9], [hx - 12, hy], [hx - 9, hy - 8], [hx - 4, hy - 12], [hx + 4, hy - 12], [hx + 9, hy - 8], [hx + 12, hy], [hx + 7, hy + 9]], (x, y) => { const k = ((x - hx) / 12) * 0.5 + ((y - hy) / 11) * 0.8; return k < -0.5 ? sunlit : k < -0.15 ? hex('#6cb84a') : (x + y * 2 + 200) % 5 < 1 ? deep : k > 0.5 ? deep : green }); q.line(hx, hy - 9, hx, hy + 7, deep) }); return }
    before(p, q => { q.poly([[hx - 11, hy], [hx + 11, hy], [hx + 10, hy + 12], [hx + 6, hy + 20 + d * 0.5], [hx - 6, hy + 20 + d * 0.5], [hx - 10, hy + 12]], deep); q.poly([[hx - 9, hy], [hx + 9, hy], [hx + 8, hy + 11], [hx + 4, hy + 17 + d * 0.5], [hx - 4, hy + 17 + d * 0.5], [hx - 8, hy + 11]], (x, y) => (Math.hypot((x - hx) * 0.9, y - hy - 7) < 4.5 ? hex('#6e2a1e') : (Math.round(x - hx) + 40) % 4 < 1 ? flesh : maw)); for (const u of [-4, 4]) fang(q, hx + u, hy + 17 + d * 0.5, -5, 0) })
    before(p, q => { q.line(hx, hy + 9, hx + w, hy + 22, hex('#c9304a'), 2); q.line(hx + w, hy + 22, hx - 3 + w, hy + 26, hex('#c9304a')); q.line(hx + 1 + w, hy + 22, hx + 4 + w, hy + 26, hex('#c9304a')) })
    before(p, q => { q.poly([[hx - 12, hy + 1], [hx - 12, hy - 4], [hx - 8, hy - 10], [hx - 3, hy - 13], [hx + 3, hy - 13], [hx + 8, hy - 10], [hx + 12, hy - 4], [hx + 12, hy + 1], [hx + 6, hy + 3], [hx - 6, hy + 3]], (x, y) => { const k = ((x - hx) / 12) * 0.5 + ((y - hy + 5) / 8) * 0.8; return k < -0.5 ? sunlit : k < -0.1 ? hex('#6cb84a') : (x + y * 2 + 200) % 5 < 1 ? deep : green }); q.rect(hx - 7, hy + 2, 14, 1, flesh); q.rect(hx - 3, hy - 1, 1, 1, INK); q.rect(hx + 2, hy - 1, 1, 1, INK) })
    before(p, q => { fang(q, hx - 6, hy + 2, 9, 1); fang(q, hx + 6, hy + 2, 9, -1) })
    before(p, q => { for (const u of [-1, 1]) { q.ellipse(hx + u * 7, hy - 4, 2.6, 2.3, hex('#ffe45a')); q.rect(hx + u * 7 - 0.5, hy - 6, 1, 4, INK); q.line(hx + u * 10, hy - 8, hx + u * 4, hy - 5, night) } })
  }, spark(p, view, step) {
    // The blue light on its brow.
    if (view === 'back') return
    const d = [0, 1, 2, 1][step % 4], w = [0, 1.5, 0, -1.5][step % 4], x = Math.round(view === 'side' ? 70 + w + 9 : 48 + w * 0.8), y = 21 + d + (view === 'side' ? -6 : -9), on = step % 2
    p.ellipse(x, y, 3.4, 2.6, hex('#2f7de0')); p.ellipse(x, y, 2.2, 1.8, hex('#7fd4ff')); p.rect(x - 1, y - 1, 2, 1, WHITE)
    for (const [u, v] of on ? [[-5, -2], [5, -3], [0, -6]] : [[-4, -4], [4, -5], [6, 0]]) p.rect(x + u, y + v, 1, 1, hex('#a8e6ff'))
  } },
} satisfies Record<string, Beast>
