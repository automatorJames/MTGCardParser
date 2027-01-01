import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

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
/** A wide hat with a pinched crown: the middle of its brim, how far that goes to either side and how far its edges curl up. */
const stetson = (q: Pixels, x: number, y: number, half: number, tall: number, curl: number, f: RGB, band: Fill, side: boolean) => {
  const c = half * 0.56, back = side ? curl * 0.7 : curl, fore = side ? curl * 0.2 : curl
  q.poly([[x - c, y + 1], [x - c + 1.5, y - tall + 2], [x - c * 0.5, y - tall - 1], [x, y - tall + 1], [x + c * 0.5, y - tall - 1], [x + c - 1.5, y - tall + 2], [x + c, y + 1]], slab(f, x - c, c * 2))
  q.line(x - 0.5, y - tall + 2, x - 0.5, y - tall + 4, lit(f, 0.6)); q.rect(Math.round(x - c), y - 3, Math.round(c * 2), 2, band)
  const edge = (u: number) => { const k = Math.abs(u) / half; return y - (u < 0 ? back : fore) * k * k * k }
  for (let u = -half; u < half; u++) { const t = edge(u), deep = Math.abs(u) > half - 2 ? 2 : Math.abs(u) > half * 0.7 ? 3 : 4; q.rect(x + u, t, 1, deep, lit(f, 0.62)); q.rect(x + u, t, 1, deep - 2, f); q.rect(x + u, t - 1, 1, 1, lit(f, 1.28)) }
}
/** A crackling line through several points, bright along its middle. */
const bolt = (p: Pixels, at: Pt[], rim: RGB, core: RGB, jag: number, step: number, wide = 3) => {
  const pts: Pt[] = []
  at.forEach((a, i) => { const b = at[i + 1]; if (!b) { pts.push(a); return } const n = Math.max(1, Math.round(Math.hypot(b[0] - a[0], b[1] - a[1]) / 5)); for (let k = 0; k < n; k++) { const j = k || i ? Math.sin(k * 2.7 + i * 1.9 + step * 2.1) * jag : 0; pts.push([a[0] + ((b[0] - a[0]) * k) / n + j * 0.5, a[1] + ((b[1] - a[1]) * k) / n + j]) } })
  pts.forEach((a, i) => { if (i) bar(p, pts[i - 1], a, wide, rim) }); pts.forEach((a, i) => { if (i) p.line(pts[i - 1][0], pts[i - 1][1], a[0], a[1], core) })
}
/** Tongues of ghost fire, or any other, going up from a place. */
const wisp = (p: Pixels, x: number, y: number, tall: number, n: number, step: number, colors: RGB[]) => {
  for (let i = 0; i < n; i++) { const u = x + (i - (n - 1) / 2) * 2, t = tall * (0.6 + 0.4 * Math.sin(i * 2.3 + step * 1.57 + x)); for (let k = 0; k < t; k++) p.rect(u + Math.round(Math.sin(k * 0.7 + step * 1.57 + i) * 0.8), y - k, k < t * 0.55 ? 2 : 1, 1, colors[Math.min(colors.length - 1, Math.floor((k / t) * colors.length))]) }
}
/** A cactus: ribs of light and dark down its length. */
const ribs = (f: RGB, lean = 0): Fill => (x, y) => { const k = (Math.round(x + y * lean) + 300) % 4; return k === 0 ? lit(f, 0.68) : k === 2 ? lit(f, 1.2) : f }
/** Spines along a limb, on both sides of it. */
const spines = (q: Pixels, at: Pt[], half: number, f: RGB, gap = 4) => at.forEach((b, i) => {
  if (!i) return
  const a = at[i - 1], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = -(b[1] - a[1]) / n, v = (b[0] - a[0]) / n
  for (let k = 2; k < n; k += gap) for (const e of [-1, 1]) { const x = a[0] + ((b[0] - a[0]) * k) / n, y = a[1] + ((b[1] - a[1]) * k) / n; q.line(x + u * e * half - 0.5, y + v * e * half - 0.5, x + u * e * (half + 1.6) - 0.5, y + v * e * (half + 1.6) - 0.5, f) }
})
/** An orange cactus flower on its bud. */
const bloom = (q: Pixels, x: number, y: number, r: number) => {
  q.ellipse(x, y + r * 0.9, r * 0.75, r, ribs(hex('#8c9a44'))); const o = hex('#f0622a')
  for (const u of [-1, -0.5, 0, 0.5, 1]) bar(q, [x, y + 1], [x + u * r * 1.25, y - r * (1.15 - Math.abs(u) * 0.35)], 2.4, u < 0 ? lit(o, 1.15) : u > 0 ? lit(o, 0.84) : o, 1.8); q.rect(x - 1, y - 1, 2, 1, FLAME)
}

/** Outlaws of Thunder Junction. */
export const THUNDERJUNCTION = {
  /** A hawk in a gunslinger's best: a tooled black hat, a blue cravat, a dark coat with white cuffs, barred wings wide open, and red lightning thrown from his claws for everybody to see. */
  slickshotShowOff: { w: 108, h: 76, body: 44, flies: true, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 56 : 54, s = legs(step), d = sink(step), up = [0, 5, 0, -5][step % 4], top = 33 + d, hip = top + 18, X = (u: number) => cx + e * u
    const coat = hex('#4c3038'), vest = hex('#4a4d5c'), blue = hex('#7688ab'), pants = hex('#39313c'), claw = hex('#c98f4e'), down = hex('#c08a58'), pale = hex('#ecc890'), dark = hex('#6e4030'), hat = hex('#34323e'), silver = hex('#b4b4c0')
    // A wing: an arm of dark coverts, and long feathers off it, each barred across.
    const wing = (q: Pixels, x: number, y: number, dir: number, t: number, k: number) => {
      const S: Pt = [x, y], W: Pt = [x + dir * 13 * k, y - 16 - up], T: Pt = [x + dir * 23 * k, y - 17 - up * 1.6]
      const at = (m: number): Pt => (m < 0.55 ? [S[0] + ((W[0] - S[0]) * m) / 0.55, S[1] + ((W[1] - S[1]) * m) / 0.55] : [W[0] + ((T[0] - W[0]) * (m - 0.55)) / 0.45, W[1] + ((T[1] - W[1]) * (m - 0.55)) / 0.45])
      for (let i = 0; i <= 9; i++) {
        const m = i / 9, r = at(m), a = 1.5 - m * 1.45 + up * 0.012, long = 21 + Math.sin(m * 2.6) * 8 - m * 6, z: Pt = [r[0] + dir * Math.cos(a) * long * k, r[1] + Math.sin(a) * long]
        const f: Fill = (u, v) => { const g = Math.hypot(u - r[0], v - r[1]); return lit(g > long - 3 ? dark : Math.round(g + i) % 7 < 2 ? dark : i % 2 ? pale : down, t) }
        before(q, h => limb(h, [r, [(r[0] + z[0]) / 2, (r[1] + z[1]) / 2], z], 4.4, f, 2.8))
      }
      before(q, h => { limb(h, [S, W, T], 7, (u, v) => lit((v + (Math.floor(u) % 6 < 3 ? 2 : 0)) % 4 === 0 && Math.floor(u) % 3 ? down : dark, t), 4); h.line(S[0], S[1] - 3, W[0], W[1] - 3, lit(down, t)) })
    }
    const foot = (q: Pixels, x: number, y: number, dir: number, t: number) => { for (const u of side ? [0, 3, -3] : [-3, 0, 3]) q.line(x, y, x + u + dir, y + 3, lit(claw, t), 2); q.rect(x - 1, y - 1, 3, 2, lit(claw, t)) }
    const leg = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 7, lit(pants, t), 4.6); const z = at[at.length - 1]; foot(q, z[0], z[1] + 2, side ? 1 : 0, t) }
    const arm = (q: Pixels, at: Pt[], t: number) => {
      const [a, b, c] = at; limb(q, [a, b], 6.4, lit(coat, t), 5.6); const m: Pt = [b[0] + (c[0] - b[0]) * 0.55, b[1] + (c[1] - b[1]) * 0.55], n: Pt = [b[0] + (c[0] - b[0]) * 0.72, b[1] + (c[1] - b[1]) * 0.72]
      limb(q, [b, m], 5.6, lit(coat, t)); bar(q, m, n, 7, hex('#f2ead8')); bar(q, n, c, 3.6, lit(claw, t)); q.ellipse(c[0], c[1], 2.6, 2.6, lit(claw, t)); const g = Math.atan2(c[1] - b[1], c[0] - b[0])
      for (const k of [-0.7, 0, 0.7]) q.line(c[0], c[1], c[0] + Math.cos(g + k) * 5 - 0.5, c[1] + Math.sin(g + k) * 5 - 0.5, hex('#ff5a4a'), 2)
    }
    const tails = (q: Pixels, pts: Pt[], t: number) => q.poly(pts, x => lit(coat, ((x + 90) % 5 < 1 ? 0.66 : 1) * t))
    if (side) {
      wing(p, cx - 1, top + 3, -1, 0.72, 0.8)
      before(p, q => arm(q, [[cx + 3, top + 4], [cx + 11, top + 4 - s], [cx + 21, top + 1 - s]], 0.8))
      before(p, q => leg(q, [[cx - 1, hip], [cx - 5 - s, hip + 9], [cx - 11 - s * 2, hip + 16]], 0.75))
      before(p, q => tails(q, [[cx - 6, hip - 5], [cx + 3, hip - 4], [cx - 2, hip + 9], [cx - 9 - s, hip + 17], [cx - 10, hip + 11], [cx - 15 - s, hip + 13]], 0.9))
      before(p, q => leg(q, [[cx + 1, hip], [cx + 10 + s, hip + 4], [cx + 7 + s * 2, hip + 15]], 1))
      before(p, q => { q.poly([[cx - 6, top + 1], [cx + 4, top], [cx + 8, top + 6], [cx + 5, hip + 1], [cx - 6, hip + 1]], slab(coat, cx - 6, 14)); q.poly([[cx + 4, top + 3], [cx + 8, top + 6], [cx + 5, hip + 1], [cx + 2, hip + 1]], vest); q.rect(cx - 6, hip - 1, 12, 2, hex('#8a5a34')); q.rect(cx + 3, hip - 1, 3, 2, silver) })
      before(p, q => { q.poly([[cx, top + 1], [cx + 7, top], [cx + 11, top + 7], [cx + 7, top + 12], [cx + 4, top + 6]], slab(blue, cx, 12)); q.rect(cx + 6, top + 3, 2, 2, GOLD) })
      before(p, q => wing(q, cx - 3, top + 4, -1, 1, 1))
      before(p, q => arm(q, [[cx, top + 5], [cx + 2 + s, top + 13], [cx + 12, top + 11 + s]], 1.1))
      const hx = cx + 5, hy = top - 8
      before(p, q => {
        q.poly([[hx - 7, hy - 5], [hx + 4, hy - 6], [hx + 7, hy - 1], [hx + 6, hy + 5], [hx + 2, hy + 10], [hx - 7, hy + 11], [hx - 9, hy + 4]], ball(down, hx, hy, 8, 9)); for (const [u, v] of [[-7, 4], [-4, 7], [-5, 1], [-1, 6], [-2, 9]]) q.rect(hx + u, hy + v, 1, 2, dark)
        q.poly([[hx + 5, hy - 2], [hx + 10, hy - 1], [hx + 13, hy + 3], [hx + 12, hy + 8], [hx + 10, hy + 4], [hx + 5, hy + 4]], hex('#a8a4a0')); q.rect(hx + 11, hy + 4, 2, 3, hex('#4c4850')); q.rect(hx + 5, hy + 1, 3, 1, GOLD); q.rect(hx + 2, hy - 1, 3, 2, hex('#ffc640')); q.rect(hx + 3, hy - 1, 1, 2, INK); q.line(hx - 1, hy - 3, hx + 6, hy - 1, dark)
      })
      before(p, q => { stetson(q, hx, hy - 7, 13, 9, 7, hat, silver, true); for (const [u, v] of [[-4, -12], [-3, -13], [-2, -14], [-1, -13], [-2, -12], [1, -12], [2, -13], [3, -14], [4, -13]]) q.rect(hx + u, hy + v, 1, 1, silver) }); return
    }
    const wings = () => { for (const u of [-1, 1]) wing(p, cx + u * 6, top + 4, u, u < 0 ? 1 : 0.9, 1) }
    const limbs = () => {
      before(p, q => leg(q, [[X(-4), hip], [X(-6), hip + 9], [X(-5 - s), hip + 18]], back ? 0.8 : 1)); before(p, q => leg(q, back ? [[X(4), hip], [X(7), hip + 7], [X(5 + s), hip + 13]] : [[cx + 4, hip], [cx + 10, hip + 4 + s], [cx + 7, hip + 14 + s]], back ? 1 : 0.9))
    }
    const arms = () => { before(p, q => arm(q, [[X(8), top + 4], [X(16), top + 9 - s], [X(26), top + 6 - s]], back ? 1 : 0.9)); before(p, q => arm(q, back ? [[X(-8), top + 4], [X(-14), top + 11], [X(-9), top + 15]] : [[cx - 8, top + 4], [cx - 14, top + 12 + s], [cx - 4, top + 14 + s]], 1.1)) }
    const hx = cx, hy = top - 8
    if (back) {
      arms(); limbs()
      before(p, q => { q.poly([[cx - 8, top + 1], [cx + 8, top + 1], [cx + 6, hip - 3], [cx - 6, hip - 3]], slab(coat, cx - 8, 16)); tails(q, [[cx - 6, hip - 4], [cx + 6, hip - 4], [cx + 11 + s, hip + 14], [cx + 4, hip + 11], [cx, hip + 2], [cx - 4, hip + 11], [cx - 11 + s, hip + 14]], 1); q.rect(cx - 6, hip - 4, 12, 1, hex('#8a5a34')) })
      wings(); before(p, q => { q.ellipse(hx, hy + 2, 8, 9, ball(down, hx, hy, 8, 9)); for (const [u, v] of [[-5, 3], [-2, 5], [2, 3], [4, 6], [-4, 8], [0, 8]]) q.rect(hx + u, hy + v, 1, 2, dark) }); before(p, q => q.poly([[cx - 7, top - 1], [cx + 7, top - 1], [cx + 6, top + 3], [cx - 6, top + 3]], blue))
    } else {
      wings(); before(p, q => tails(q, [[cx - 8, hip - 5], [cx + 8, hip - 5], [cx + 13 + s, hip + 13], [cx + 3, hip + 8], [cx - 3, hip + 8], [cx - 13 + s, hip + 13]], 0.75)); limbs()
      before(p, q => { q.poly([[cx - 9, top + 1], [cx + 9, top + 1], [cx + 7, hip + 2], [cx - 7, hip + 2]], slab(coat, cx - 9, 18)); q.poly([[cx - 4, top + 2], [cx + 4, top + 2], [cx + 4, hip], [cx - 4, hip]], vest); for (const v of [11, 14]) q.rect(cx, top + v, 1, 1, silver); q.rect(cx - 7, hip, 14, 2, hex('#8a5a34')); q.rect(cx - 2, hip - 1, 4, 3, silver) })
      arms()
      before(p, q => { q.ellipse(hx, hy + 1, 8, 9, ball(down, hx, hy, 8, 9)); for (const u of [-6, -4, 4, 6]) q.rect(hx + u - 0.5, hy + 5, 1, 2, dark) })
      before(p, q => { q.poly([[cx, top + 1], [cx - 9, top - 2], [cx - 8, top + 6]], blue); q.poly([[cx, top + 1], [cx + 9, top - 2], [cx + 8, top + 6]], lit(blue, 0.8)); q.poly([[cx - 1, top + 1], [cx + 1, top + 1], [cx + 4, top + 11], [cx, top + 9], [cx - 4, top + 11]], lit(blue, 1.15)); q.rect(cx - 1.5, top, 3, 3, GOLD) })
      for (const u of [-1, 1]) { const x = u < 0 ? hx - 7 : hx + 4; p.rect(x, hy - 1, 3, 3, hex('#ffc640')); p.rect(x + 1, hy, 1, 2, INK); p.line(hx + u * 7 - 0.5, hy - 3, hx + u * 2 - 0.5, hy - 0.6, INK) }
      before(p, q => { q.poly([[hx - 2, hy - 1], [hx + 2, hy - 1], [hx + 3, hy + 3], [hx + 1, hy + 7], [hx + 1, hy + 10], [hx - 1, hy + 10], [hx - 1, hy + 7], [hx - 3, hy + 3]], slab(hex('#b8b2aa'), hx - 3, 6)); q.rect(hx - 1, hy + 6, 2, 4, hex('#4c4850')); q.rect(hx - 2, hy, 4, 1, GOLD) })
    }
    before(p, q => { stetson(q, hx, hy - 7, 14, 10, 7, hat, silver, false); for (const [u, v] of [[-5, -12], [-5, -13], [-4, -14], [-3, -14], [-2, -13], [-3, -12], [4, -12], [4, -13], [3, -14], [2, -14], [1, -13], [2, -12], [0, -15], [-1, -15]]) q.rect(hx + u, hy + v, 1, 1, silver) })
  }, spark(p, view, step) {
    const side = view === 'side', e = view === 'back' ? -1 : 1, cx = side ? 56 : 54, s = legs(step), top = 33 + sink(step), red = hex('#ee2f3c'), pink = hex('#ffd2cc'), X = (u: number) => cx + e * u, w = [0, 2, 0, -2][step % 4]
    if (side) { bolt(p, [[cx + 25, top + 1 - s], [cx + 34, top - 5 + w], [cx + 42, top - 9]], red, pink, 1.6, step); bolt(p, [[cx + 16, top + 11 + s], [cx + 30, top + 16 + w], [cx + 37, top + 10]], red, pink, 1.6, step + 1); p.rect(cx + 42, top - 11, 2, 2, WHITE) }
    else {
      if (e > 0) bolt(p, [[X(30), top + 6 - s], [X(37), top + 1 + w], [X(45), top - 6]], red, pink, 1.6, step)
      bolt(p, [[X(-32), top + 32 + w], [X(-16), top + 35], [X(8), top + 33 - w], [X(28), top + 26], [X(38), top + 13 + w]], red, pink, 3, step + 2, 4); bolt(p, [[X(-16), top + 35], [X(-27), top + 24 + w], [X(-38), top + 22]], red, pink, 2, step)
      if (e > 0) { p.ellipse(cx + 1, top + 13 + s, 2.4, 2.4, red); p.rect(cx, top + 12 + s, 2, 2, pink) }
    }
  } },

  /** A small skeleton under a large hat, off with your watch: violet lights for eyes, a blue vest in rags, a strap and a satchel, a buckle as big as his hips, and green ghost fire in all his joints. */
  tinybonesPickpocket: { w: 70, h: 62, body: 46, glow: 0.08, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 33 : 35, foot = 60, s = legs(step), d = sink(step), top = foot - 27 + d, hip = top + 11, X = (u: number) => cx + e * u
    const bone = hex('#e8dcb8'), old = hex('#a8946c'), vest = hex('#35507c'), rag = hex('#223250'), strap = hex('#8a5432'), pants = hex('#40384a'), boot = hex('#5c3a34'), hat = hex('#555a70'), silver = hex('#d4dbe6')
    const leg = (q: Pixels, at: Pt[], t: number) => {
      const [a, b, c] = at; limb(q, [a, [a[0] + (b[0] - a[0]) * 0.7, a[1] + (b[1] - a[1]) * 0.7]], 6.6, lit(pants, t), 6); q.ellipse(b[0], b[1], 2.9, 2.7, lit(bone, t)); q.rect(b[0], b[1], 1, 1, old); bar(q, [b[0] + (c[0] - b[0]) * 0.3, b[1] + (c[1] - b[1]) * 0.3], c, 5, lit(boot, t))
      if (side) q.poly([[c[0] - 3, c[1] - 2], [c[0] + 2, c[1] - 2], [c[0] + 6, c[1] + 1], [c[0] + 6, c[1] + 3], [c[0] - 3, c[1] + 3]], lit(boot, t)); else q.rect(c[0] - 3, c[1] - 1, 6, 4, lit(boot, t)); q.rect(c[0] - 3, c[1] + 2, side ? 9 : 6, 1, lit(boot, t * 0.6))
    }
    // An arm is a torn sleeve, then only bones.
    const arm = (q: Pixels, at: Pt[], t: number) => { const [a, b, c] = at; limb(q, [a, [a[0] + (b[0] - a[0]) * 0.6, a[1] + (b[1] - a[1]) * 0.6]], 5.6, lit(vest, t), 6.4); bar(q, [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2], b, 2.4, lit(bone, t)); q.ellipse(b[0], b[1], 2, 2, lit(bone, t)); bar(q, b, c, 3, lit(bone, t)); q.ellipse(c[0], c[1], 2.6, 2.4, lit(hex('#4a3a3c'), t)); const g = Math.atan2(c[1] - b[1], c[0] - b[0]); for (const k of [-0.7, 0, 0.7]) q.line(c[0] - 0.5 + Math.cos(g + k) * 2, c[1] - 0.5 + Math.sin(g + k) * 2, c[0] - 0.5 + Math.cos(g + k) * 4.4, c[1] - 0.5 + Math.sin(g + k) * 4.4, lit(bone, t)) }
    // What he has just found: a pocket watch and a sheriff's star, on one chain.
    const loot = (q: Pixels, x: number, y: number) => { const w = s; for (let i = 0; i < 6; i++) q.rect(x + Math.round((w * i) / 5), y + i, 1, 1, i % 2 ? silver : hex('#7c8496')); q.ellipse(x + w + 0.5, y + 9, 3.6, 3.6, GOLD); q.ellipse(x + w + 0.5, y + 9, 2.4, 2.4, WHITE); q.rect(x + w, y + 7, 1, 2, INK); q.rect(x + w, y + 9, 2, 1, INK) }
    const star = (q: Pixels, x: number, y: number) => { q.poly([[x, y - 4], [x + 1.5, y - 1], [x + 4, y - 1], [x + 2, y + 1], [x + 3, y + 4], [x, y + 2.4], [x - 3, y + 4], [x - 2, y + 1], [x - 4, y - 1], [x - 1.5, y - 1]], silver); q.rect(x - 0.5, y, 1, 1, hex('#7c8496')) }
    const bag = (q: Pixels, x: number, y: number) => { q.poly([[x - 5, y], [x + 5, y], [x + 6, y + 8], [x - 5, y + 9]], slab(strap, x - 5, 11)); q.poly([[x - 5, y], [x + 5, y], [x + 5, y + 4], [x, y + 6], [x - 5, y + 4]], lit(strap, 1.2)); q.rect(x - 1, y + 4, 2, 2, GOLD) }
    const hy = top - 7, band: Fill = x => ((x + 90) % 4 < 2 ? GOLD : hex('#6e4226'))
    if (side) {
      before(p, q => arm(q, [[cx + 1, top + 3], [cx + 7, top + 7], [cx + 14, top + 2 - s]], 0.85)); before(p, q => { loot(q, cx + 18, top + 4 - s); star(q, cx + 13, top + 9 - s) })
      before(p, q => leg(q, [[cx - 1, hip + 1], [cx + 1 - s * 4, hip + 7], s < 0 ? [cx + 4, foot - 4] : s > 0 ? [cx - 11, hip + 9] : [cx - 7, hip + 12]], 0.75)); before(p, q => leg(q, [[cx, hip + 1], [cx + 2 + s * 4, hip + 7], s > 0 ? [cx + 5, foot - 4] : s < 0 ? [cx - 10, hip + 9] : [cx + 1, foot - 3]], 1))
      before(p, q => { q.poly([[cx - 5, top + 1], [cx + 4, top], [cx + 5, hip], [cx - 4, hip]], vest); q.poly([[cx + 2, top + 2], [cx + 5, top + 3], [cx + 4, hip], [cx + 2, hip]], rag); for (const v of [3, 5, 7]) q.rect(cx + 3, top + v, 3, 1, bone); q.poly([[cx - 5, hip - 3], [cx - 1, hip - 2], [cx - 4, hip + 3], [cx - 7, hip + 2]], rag); q.rect(cx - 4, hip, 9, 2, strap); q.rect(cx + 3, hip - 1, 3, 4, GOLD); q.line(cx - 3, top + 1, cx + 4, top + 8, strap, 2) })
      before(p, q => bag(q, cx - 6, hip - 1 + d)); before(p, q => arm(q, [[cx - 2, top + 3], [cx - 7 + s, top + 8], [cx - 1 + s * 2, top + 11]], 1.05))
      before(p, q => { const x = cx + 2; q.poly([[x - 8, hy - 5], [x + 6, hy - 6], [x + 8, hy], [x + 8, hy + 3], [x + 3, hy + 4], [x - 4, hy + 4], [x - 8, hy + 1]], ball(bone, x, hy - 1, 9, 7)); q.ellipse(x + 4, hy - 0.5, 2.6, 2.6, hex('#2c2440')); q.rect(x + 7, hy + 1, 1, 1, old); q.poly([[x - 1, hy + 4], [x + 8, hy + 3], [x + 8, hy + 6], [x + 1, hy + 7]], bone); for (let i = 0; i < 4; i++) q.rect(x + 2 + i * 2, hy + 3, 1, 3, old); q.ellipse(x - 2, hy + 2, 1.4, 1.4, old) })
      before(p, q => { stetson(q, cx + 1, hy - 7, 16, 10, 5, hat, band, true); q.rect(cx + 5, hy - 12, 4, 4, bone); q.rect(cx + 7, hy - 11, 1, 1, INK) }); return
    }
    const run = () => { before(p, q => leg(q, s > 0 ? [[X(-3), hip + 1], [X(-6), hip + 5], [X(-6), hip + 10]] : [[X(-3), hip + 1], [X(-5), hip + 7], [X(-5), foot - 3]], back ? 0.85 : 1)); before(p, q => leg(q, s < 0 ? [[X(3), hip + 1], [X(6), hip + 5], [X(6), hip + 10]] : [[X(3), hip + 1], [X(5), hip + 7], [X(5), foot - 3]], back ? 1 : 0.85)) }
    const arms = () => { before(p, q => arm(q, [[X(7), top + 3], [X(14), top + 7], [X(21), top + 2 - s]], back ? 1 : 0.9)); before(p, q => { loot(q, X(25), top + 4 - s); star(q, X(19), top + 11 - s) }); before(p, q => arm(q, back ? [[X(-7), top + 3], [X(-13), top + 9], [X(-8), top + 12 + s]] : [[cx - 7, top + 3], [cx - 15, top + 7 + s], [cx - 11, top - 2 + s]], 1.05)) }
    run()
    if (back) {
      arms(); before(p, q => { q.poly([[cx - 8, top], [cx + 8, top], [cx + 6, hip + 1], [cx + 3, hip - 1], [cx, hip + 2], [cx - 3, hip], [cx - 6, hip + 2]], slab(vest, cx - 8, 16)); q.rect(cx - 5, hip, 10, 2, strap); q.line(cx - 7, hip - 2, cx + 5, top, strap, 2) })
      before(p, q => bag(q, X(10), hip - 2 + d)); before(p, q => q.ellipse(cx, hy, 8, 7, ball(bone, cx, hy, 8, 7))); p.line(cx + 2, hy - 1, cx + 4, hy + 3, old)
    } else {
      before(p, q => { q.poly([[cx - 8, top], [cx + 8, top], [cx + 6, hip + 1], [cx - 6, hip + 1]], rag); for (const v of [2, 4, 6, 8]) q.rect(cx - 4, top + v, 8, 1, bone); q.rect(cx - 1, top, 2, 11, bone); for (const u of [-1, 1]) q.poly([[cx + u * 9, top], [cx + u * 3, top], [cx + u * 5, top + 6], [cx + u * 5, hip], [cx + u * 7, hip + 3], [cx + u * 8, hip - 1]], lit(vest, u < 0 ? 1.1 : 0.85)) })
      before(p, q => bag(q, cx + 10, hip - 2 + d)); before(p, q => { q.line(cx - 7, top + 1, cx + 6, hip - 2, strap, 3); q.rect(cx - 2, top + 4, 4, 4, GOLD); q.rect(cx - 1, top + 5, 2, 2, strap) })
      before(p, q => { q.rect(cx - 6, hip, 12, 2, strap); q.ellipse(cx, hip + 1, 3.6, 3, GOLD); q.rect(cx - 1, hip, 2, 2, hex('#8a6420')) }); arms()
      before(p, q => { q.ellipse(cx, hy - 1, 8.5, 7, ball(bone, cx, hy - 1, 8, 7)); q.poly([[cx - 6, hy + 3], [cx + 6, hy + 3], [cx + 5, hy + 8], [cx - 5, hy + 8]], bone) })
      for (const u of [-1, 1]) p.ellipse(cx + u * 4, hy, 3, 2.9, hex('#2c2440')); p.rect(cx - 1, hy + 2, 2, 2, old); p.rect(cx - 5, hy + 5, 10, 1, old); for (let i = 0; i < 5; i++) p.rect(cx - 4 + i * 2, hy + 4, 1, 3, old)
    }
    before(p, q => { stetson(q, cx, hy - 7, 17, 11, 4, hat, band, false); if (!back) { q.rect(cx - 3, hy - 13, 6, 4, bone); q.rect(cx - 2, hy - 9, 4, 1, bone); q.rect(cx - 2, hy - 12, 1, 2, INK); q.rect(cx + 1, hy - 12, 1, 2, INK) } })
  }, spark(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 33 : 35, s = legs(step), d = sink(step), top = 33 + d, hip = top + 11, hy = top - 7, X = (u: number) => cx + e * u, g = ['#2fae84', '#55e6ac', '#b6ffdc'].map(hex), eye = hex('#8c6cff'), lite = hex('#e2d8ff')
    if (side) { p.rect(cx + 5, hy - 2, 2, 3, eye); p.rect(cx + 6, hy - 1, 1, 1, lite); wisp(p, cx - 9 + s, top + 7, 5, 2, step, g); wisp(p, cx + 7, top + 6, 4, 2, step + 1, g); wisp(p, cx + 2 + s * 4, hip + 5, 3, 2, step, g); wisp(p, cx - 9, hip + 11, 3, 1, step + 2, g); return }
    if (!back) for (const u of [-1, 1]) { const x = u < 0 ? cx - 5 : cx + 3; p.rect(x, hy - 1, 2, 3, eye); p.rect(x + (u < 0 ? 1 : 0), hy - 1, 1, 1, lite) }
    if (!back) { wisp(p, X(-16), top + 5 + s, 6, 2, step, g); for (const v of [3, 5, 7]) p.rect(cx + 2, top + v, 2, 1, g[1]) } else wisp(p, X(-15), top + 7, 5, 2, step, g)
    wisp(p, X(15), top + 6, 6, 2, step + 1, g); wisp(p, X(-9), hip + 7, 4, 2, step + 2, g); wisp(p, X(9), hip + 9, 4, 2, step, g)
  } },

  /** A cactus that got up: a long head of spines without a face, six arms, blue light between its ribs, a mane and a vest of brown rags, and a flower it is coaxing open between two glowing hands. */
  bristlyBill: { w: 100, h: 90, body: 50, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 42 : 50, foot = 88, s = legs(step), d = sink(step), top = foot - 56 + d, hip = top + 27, X = (u: number) => cx + e * u
    const green = hex('#93994a'), dim = hex('#6c7638'), thorn = hex('#dcd98c'), rag = hex('#74503a'), dark = hex('#4a3028'), mane = hex('#574646'), blue = hex('#63c4ee'), deep = hex('#235a80')
    const arm = (q: Pixels, at: Pt[], t: number, hand: RGB | null, wide = 6.4) => {
      const f = lit(green, t); limb(q, at, wide, lit(dim, t), wide * 0.66); limb(q, at.map(([x, y]): Pt => [x - 0.6, y - 1]), wide - 2.4, f, wide * 0.66 - 1.6); at.forEach((a, i) => { if (i) q.line(at[i - 1][0] - 1, at[i - 1][1] - 2, a[0] - 1, a[1] - 2, lit(f, 1.25)) }); spines(q, at, wide * 0.42, lit(thorn, t), 5); const c = at[at.length - 1], b = at[at.length - 2], g = Math.atan2(c[1] - b[1], c[0] - b[0]), h = hand ?? lit(rag, 1.15 * t); q.ellipse(c[0], c[1], 2.7, 2.7, h)
      for (const k of [-0.9, -0.3, 0.35, 0.95]) q.line(c[0] - 0.5, c[1] - 0.5, c[0] - 0.5 + Math.cos(g + k) * 6, c[1] - 0.5 + Math.sin(g + k) * 6, k < 0 ? lit(h, 1.2) : h, 2)
    }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift, at: Pt[] = [[x, hip - 1], [(x + x1) / 2 + (side ? 2 : 0), hip + 13], [x1, f - 5]]; limb(q, at, 11, ribs(lit(green, t), 0.1), 8.4); spines(q, at, 4.8, lit(thorn, t), 5); const l = x1 - 5; for (const u of side ? [0, 4, 8] : [0, 3.6, 7.2]) q.ellipse(l + u + 1.5, f - 2, 2.6, 2.4, lit(dim, t * 1.1)); q.rect(l, f - 1, side ? 12 : 10, 1, lit(dim, t * 0.8)) }
    const pad = (q: Pixels, x: number, y: number, r: number, t: number) => { q.ellipse(x, y, r, r * 1.05, ball(lit(green, t), x, y, r, r)); for (const [u, v] of [[-0.5, -0.4], [0.1, -0.6], [-0.1, 0], [0.5, -0.1], [-0.6, 0.3], [0.2, 0.5]]) q.rect(x + u * r, y + v * r, 1, 2, lit(thorn, t)); for (let i = 0; i < 9; i++) { const a = -2.9 + i * 0.33; q.line(x + Math.cos(a) * r - 0.5, y + Math.sin(a) * r, x + Math.cos(a) * (r + 2) - 0.5, y + Math.sin(a) * (r + 2), lit(thorn, t)) } }
    const fur = (q: Pixels, x: number, y: number, n: number, gap: number, t: number) => { for (let i = 0; i < n; i++) { const u = x + (i - (n - 1) / 2) * gap, k = (i - (n - 1) / 2) / n; bar(q, [u, y + 4], [u + k * 13, y - 5 - (i % 2) * 2 + Math.abs(k) * 8], 4, lit(mane, (i % 2 ? 1.25 : 0.85) * t), 1) } }
    const head = (q: Pixels, x: number, y: number) => {
      // Narrow where the light shows through at the neck, widest at the brow, ragged up to a point.
      const half = (v: number) => (v > 7 ? 4 : v > 4 ? 6 : v > -5 ? 8 : 8 - (-5 - v) * 0.85)
      for (let v = -13; v < 14; v++) { const h = half(v) + (v <= 7 && (v + 20) % 4 === 0 ? 1 : 0); for (let u = -Math.round(h); u < Math.round(h); u++) { const k = (u + 0.5) / h; q.rect(x + u, y + v, 1, 1, v > 7 ? (v % 2 ? (back ? deep : blue) : dim) : k > 0.68 ? lit(dim, 0.85) : Math.abs(k - 0.3) < 0.09 || Math.abs(k + 0.3) < 0.09 ? lit(dim, 0.9) : k < -0.45 ? lit(green, 1.25) : green) } }
      for (const v of [-9, -5, -1, 3]) for (const u of [-1, 1]) q.line(x + u * half(v) - 0.5, y + v, x + u * (half(v) + 3) - 0.5, y + v - 2, thorn); for (const u of [-1, 2]) q.line(x + u - 0.5, y - 12, x + u * 1.6 - 0.5, y - 15, thorn)
      for (const [u, v] of [[-5, -3], [-1, -7], [4, -4], [0, -1], [-4, 3], [3, 3], [1, -11]]) q.rect(x + u, y + v, 1, 2, thorn)
    }
    // Ribs of wood, and light in the gaps.
    const chest: Fill = (x, y) => { const k = (Math.round(y - top - Math.abs(x + 0.5 - cx) * 0.35) + 60) % 5; return Math.abs(x + 0.5 - cx) < 1.5 ? lit(rag, 1.2) : k === 0 ? blue : k === 1 ? deep : lit(hex('#95683e'), x > cx + 3 ? 0.8 : 1) }
    const tatters = (q: Pixels, l: number, r: number, y: number, long: number, t: number) => { const pts: Pt[] = [[l + 2, y], [r - 2, y], [r, y + long * 0.7]], n = Math.max(2, Math.round((r - l) / 4)); for (let i = 0; i < n; i++) { const u = r - ((r - l) * (i + 0.5)) / n; pts.push([u + s * 0.7, y + long * (i % 2 ? 0.8 : 1.08)], [u - (r - l) / n / 2, y + long * 0.62]) } q.poly(pts, x => lit((x + 90) % 5 < 1 ? dark : rag, t)) }
    if (side) {
      for (const [a, b, c, t] of [[[3, 6], [14, 11], [27, 7 - s], 0.7], [[3, 14], [13, 19], [24, 20 + s], 0.72]] as [Pt, Pt, Pt, number][]) before(p, q => arm(q, [[cx + a[0], top + a[1]], [cx + b[0], top + b[1]], [cx + c[0], top + c[1]]], t, null))
      before(p, q => arm(q, [[cx + 3, top + 10], [cx + 14, top + 17], [cx + 23, top + 13 + s]], 0.85, blue))
      before(p, q => leg(q, cx - 1, cx - 2 - s * 6, s < 0 ? 2 : 0, 0.75)); before(p, q => leg(q, cx, cx + 1 + s * 6, s > 0 ? 2 : 0, 1))
      before(p, q => { q.poly([[cx - 8, top + 1], [cx + 6, top], [cx + 10, top + 9], [cx + 7, hip + 2], [cx - 7, hip + 2]], ribs(green)); q.poly([[cx + 4, top + 3], [cx + 9, top + 5], [cx + 10, top + 10], [cx + 7, hip], [cx + 3, hip]], (_, y) => ((y - top + 50) % 5 === 0 ? blue : (y - top + 50) % 5 === 1 ? deep : hex('#95683e'))) })
      before(p, q => tatters(q, cx - 11, cx + 5, top + 5, 33, 1)); before(p, q => fur(q, cx - 3, top + 2, 7, 3, 1)); before(p, q => head(q, cx + 4, top - 11))
      before(p, q => bloom(q, cx + 30, top + 5, 4.5)); before(p, q => arm(q, [[cx - 3, top + 17], [cx + 1, top + 25], [cx + 15, top + 25 + s]], 0.95, null, 5.6)); before(p, q => arm(q, [[cx - 1, top + 11], [cx + 6, top + 19], [cx + 22, top + 15 - s]], 1.1, blue)); before(p, q => arm(q, [[cx - 4, top + 6], [cx - 9 - s, top + 17], [cx - 1 - s * 2, top + 28]], 1, null, 7)); before(p, q => pad(q, cx - 4, top + 8, 6.5, 1)); return
    }
    before(p, q => tatters(q, cx - 13, cx + 13, top + 6, 36, 0.7)); before(p, q => { leg(q, cx - 7, cx - 9.5, s > 0 ? 3 : 0, 1); leg(q, cx + 7, cx + 9.5, s < 0 ? 3 : 0, 0.85) })
    const outer = () => {
      before(p, q => arm(q, [[X(12), top + 6], [X(25), top + 8], [X(37), top - 1 - s]], back ? 1 : 0.9, null, 7)); before(p, q => arm(q, [[X(9), top + 18], [X(19), top + 25], [X(33), top + 24 + s]], back ? 0.95 : 0.85, null, 5.6))
      before(p, q => arm(q, [[X(-12), top + 6], [X(-22), top + 17 + s], [X(-25), top + 30 + s]], 1.05, null, 7))
    }
    outer()
    if (back) {
      before(p, q => arm(q, [[X(-9), top + 17], [X(-19), top + 24], [X(-33), top + 19 - s]], 0.95, null, 5.6))
      before(p, q => q.poly([[cx - 11, top + 1], [cx + 11, top + 1], [cx + 9, hip + 2], [cx - 9, hip + 2]], ribs(green))); before(p, q => tatters(q, cx - 12, cx + 12, top + 3, 36, 1)); for (const [u, v] of [[-6, 13], [4, 17], [-2, 24]]) { p.poly([[cx + u, top + v], [cx + u + 4, top + v + 2], [cx + u + 1, top + v + 7]], dim); p.rect(cx + u + 1, top + v + 2, 2, 1, blue) }
    } else {
      before(p, q => { q.poly([[cx - 11, top + 1], [cx + 11, top + 1], [cx + 9, hip + 2], [cx - 9, hip + 2]], ribs(green)); q.poly([[cx - 7, top + 2], [cx + 7, top + 2], [cx + 7, top + 16], [cx + 4, hip + 2], [cx - 4, hip + 2], [cx - 7, top + 16]], chest) })
      for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 13, top + 2], [cx + u * 6, top + 1], [cx + u * 7, top + 14], [cx + u * 6, hip + 4], [cx + u * 8 + s, hip + 15], [cx + u * 10, hip + 6], [cx + u * 13 + s, hip + 12], [cx + u * 12, hip - 4]], x => lit((x + 90) % 5 < 1 ? dark : rag, u < 0 ? 1.1 : 0.88)))
      before(p, q => arm(q, [[cx - 10, top + 17], [cx - 19, top + 24], [cx - 33, top + 19 - s]], 1, null, 5.6))
    }
    before(p, q => fur(q, cx, top + 2, 13, 3, 1))
    for (const u of [-1, 1]) before(p, q => pad(q, cx + u * 16, top + 8, 6.6, u < 0 ? 1.08 : 0.9))
    before(p, q => head(q, cx, top - 11)); if (back) before(p, q => fur(q, cx, top + 4, 7, 3, 1.1))
    before(p, q => bloom(q, X(41), top - 6 - s, 4)); if (back) return
    before(p, q => arm(q, [[cx + 15, top + 12], [cx + 27, top + 20], [cx + 23, top + 19 - s]], 0.95, blue, 6)); before(p, q => arm(q, [[cx - 11, top + 14], [cx - 8, top + 25], [cx + 7, top + 21 + s]], 1.1, blue, 6.4)); before(p, q => bloom(q, cx + 15, top + 13, 5.5))
  }, spark(p, view, step) {
    if (view === 'back') return
    const side = view === 'side', cx = side ? 42 : 50, top = 32 + sink(step), x = side ? cx + 29 : cx + 16, y = top + (side ? 13 : 21), f = hex('#8fe0ff'), t = step * 1.57
    for (const k of [0, 2.1, 4.2]) { const a = k + t * 0.5; for (let i = 0; i < 9; i++) p.set(x + Math.cos(a + i * 0.28) * (9 - i * 0.3), y + Math.sin(a + i * 0.28) * 6 + Math.sin(i + t), i % 3 ? f : WHITE) }
    for (let i = 0; i < 4; i++) p.set(x - 6 + i * 4, y - 9 - ((step * 2 + i * 3) % 7), f)
  } },

  /** A man in black whose hat is on fire, which he prefers: white-hot eyes, long locks, spikes on one shoulder, bullets round his waist, spurs, and a rope of flame between his hands. */
  kaervekPunisher: { w: 88, h: 80, body: 46, glow: 0.1, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 42 : 44, foot = 78, s = legs(step), d = sink(step), top = foot - 41 + d, hip = top + 18, X = (u: number) => cx + e * u
    const skin = hex('#7c4e38'), coat = hex('#3c4152'), deep = hex('#242735'), vest = hex('#7a5a3c'), pants = hex('#54453c'), boot = hex('#a07a4c'), iron = hex('#7e8496'), lock = hex('#2a2228'), hat = hex('#332d36')
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift; limb(q, [[x, hip], [(x + x1) / 2 + (side ? 2 : 0), hip + 10], [x1, f - 6]], 8, lit(pants, t), 6); q.poly([[x1 - 4, f - 12], [x1 + 4, f - 12], [x1 + 3, f], [x1 - 3, f]], lit(boot, t)); q.rect(x1 - 4.5, f - 12, 9, 2, lit(boot, t * 1.25)); q.rect(x1 - 4, f - 7, 8, 1, lit(boot, t * 0.6))
      if (side) { q.poly([[x1 - 3, f - 4], [x1 + 3, f - 4], [x1 + 8, f - 1], [x1 + 8, f], [x1 - 3, f]], lit(boot, t)); q.rect(x1 - 6, f - 5, 3, 1, iron); q.rect(x1 - 7, f - 6, 1, 3, GOLD) } else { q.rect(x1 - 4, f - 3, 8, 3, lit(boot, t * 1.1)); q.rect(x1 - 4.5, f - 4, 2, 2, GOLD); q.rect(x1 + 3, f - 4, 2, 2, GOLD) } q.rect(x1 - 3, f - 1, side ? 11 : 6, 1, lit(boot, t * 0.5))
    }
    const arm = (q: Pixels, at: Pt[], t: number) => { const [a, b, c] = at; limb(q, at, 6.6, lit(coat, t), 5); bar(q, [b[0] + (c[0] - b[0]) * 0.6, b[1] + (c[1] - b[1]) * 0.6], [b[0] + (c[0] - b[0]) * 0.8, b[1] + (c[1] - b[1]) * 0.8], 7, lit(iron, t)); q.ellipse(c[0], c[1], 3, 3, lit(skin, t)); q.line(a[0] - 2, a[1], b[0] - 2, b[1], lit(coat, t * 1.3)) }
    const spikes = (q: Pixels, x: number, y: number, dir: number) => { for (const [u, v] of [[-2, -10], [3, -9], [7, -6], [9, -1], [8, 4]]) bar(q, [x, y], [x + dir * u, y + v], 4, lit(iron, u > 5 ? 0.7 : 0.95), 0.8); q.ellipse(x, y + 1, 5, 4.4, ball(hex('#4c4e60'), x, y, 5, 4)) }
    const cloth = (f: RGB, t: number): Fill => x => lit(f, ((x + 90) % 6 < 1 ? 0.68 : 1) * t), hx = cx + (side ? 3 : 0), hy = top - 8
    const burnt = (q: Pixels) => { stetson(q, hx, hy - 6, 14, 7, 4, hat, EMBER, side); for (let u = -6; u < 6; u++) q.rect(hx + u, hy - 13 + ((u + 20) % 3), 1, 2, (u + 20) % 2 ? EMBER : FLAME) }
    if (side) {
      before(p, q => arm(q, [[cx + 2, top + 4], [cx + 9, top + 9], [cx + 20, top + 3 - s]], 0.8)); before(p, q => leg(q, cx - 1, cx - 2 - s * 6, s < 0 ? 1 : 0, 0.72)); before(p, q => leg(q, cx, cx + 1 + s * 6, s > 0 ? 1 : 0, 1))
      before(p, q => { q.poly([[cx - 6, top + 1], [cx + 5, top], [cx + 8, top + 7], [cx + 6, hip + 2], [cx - 6, hip + 2]], vest); for (const v of [5, 9, 13]) q.line(cx + 2, top + v, cx + 7, top + v + 1, lit(vest, 0.6)) })
      before(p, q => { q.poly([[cx - 7, top + 1], [cx + 3, top + 1], [cx + 4, hip], [cx + 5 - s, hip + 13], [cx - 2, hip + 16], [cx - 9 - d, hip + 14], [cx - 15 - d * 2, hip + 15], [cx - 8, hip - 3]], cloth(coat, 1)) }); for (let i = 0; i < 7; i++) p.rect(cx - 6 + i * 2, hip - 1, 1, 3, GOLD)
      before(p, q => arm(q, [[cx - 2, top + 5], [cx - 1 - s, top + 13], [cx + 11, top + 14 + s]], 1.15)); before(p, q => spikes(q, cx - 3, top + 3, -1))
      before(p, q => { q.poly([[hx - 5, hy - 5], [hx + 6, hy - 5], [hx + 7, hy - 1], [hx + 9, hy + 2], [hx + 7, hy + 3], [hx + 6, hy + 8], [hx, hy + 9], [hx - 5, hy + 6]], skin); q.rect(hx + 3, hy + 6, 4, 2, lock); q.rect(hx + 4, hy + 4, 3, 1, lit(skin, 0.5)); for (let i = 0; i < 4; i++) limb(q, [[hx - 1 - i * 2, hy - 3], [hx - 3 - i * 2, hy + 5], [hx - 4 - i * 2.4 - s, hy + 12 - i]], 2.4, i % 2 ? lit(lock, 1.2) : lock, 1.8); q.line(hx + 2, hy - 3, hx + 7, hy - 1, lock) })
      before(p, burnt); return
    }
    before(p, q => q.poly([[cx - 8, top + 4], [cx + 8, top + 4], [cx + 15 + d, hip + 16], [cx + 8, hip + 13], [cx - 8, hip + 13], [cx - 15 - d, hip + 16]], cloth(deep, 1))); before(p, q => leg(q, cx - 5, cx - 7, s > 0 ? 3 : 0, back ? 0.85 : 1)); before(p, q => leg(q, cx + 5, cx + 8, s < 0 ? 3 : 0, back ? 1 : 0.85))
    const arms = () => { before(p, q => arm(q, [[X(9), top + 4], [X(17), top + 11], [X(24), top + 2 - s]], back ? 1.15 : 0.95)); before(p, q => arm(q, [[X(-9), top + 4], [X(-17), top + 11], [X(-23), top + 16 + s]], back ? 0.95 : 1.15)); before(p, q => spikes(q, X(-11), top + 3, -e)) }
    if (back) {
      arms(); before(p, q => { q.poly([[cx - 10, top + 1], [cx + 10, top + 1], [cx + 7, hip - 2], [cx + 15 + d, hip + 16], [cx + 8, hip + 14], [cx + 2, hip + 17], [cx, hip + 5], [cx - 2, hip + 17], [cx - 8, hip + 14], [cx - 15 - d, hip + 16], [cx - 7, hip - 2]], cloth(coat, 1)) }); for (let i = 0; i < 7; i++) p.rect(cx - 6 + i * 2, hip - 2, 1, 2, GOLD); before(p, q => spikes(q, X(-11), top + 3, -e))
      before(p, q => { q.ellipse(hx, hy, 7.5, 8, lock); for (let i = 0; i < 6; i++) limb(q, [[hx - 5 + i * 2, hy - 3], [hx - 6 + i * 2.4, hy + 7], [hx - 7 + i * 2.8 + s, hy + 13 - (i % 2) * 2]], 2.4, i % 2 ? lit(lock, 1.2) : lock, 1.8) })
    } else {
      before(p, q => { q.poly([[cx - 8, top], [cx + 8, top], [cx + 6, hip + 2], [cx - 6, hip + 2]], slab(vest, cx - 7, 14)); for (const v of [3, 7, 11]) for (let u = -5; u < 6; u += 4) { q.poly([[cx + u - 2, top + v], [cx + u + 2, top + v], [cx + u, top + v + 4]], lit(vest, 1.3)) } q.rect(cx - 7, hip - 1, 14, 3, hex('#4c3026')); for (let i = 0; i < 7; i++) q.rect(cx - 6 + i * 2, hip - 2, 1, 4, GOLD) })
      for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 10, top + 1], [cx + u * 4, top], [cx + u * 7, top + 9], [cx + u * 6, hip + 2], [cx + u * 9 + s, hip + 16], [cx + u * (15 + d), hip + 15], [cx + u * 9, hip - 2]], cloth(coat, u < 0 ? 1.12 : 0.9)))
      arms(); before(p, q => { for (const u of [-1, 1]) for (let i = 0; i < 2; i++) limb(q, [[hx + u * (5 + i), hy - 3], [hx + u * (7 + i * 1.5), hy + 6], [hx + u * (7 + i * 2.4) + s, hy + 13 - i * 2]], 2.4, i ? lit(lock, 1.2) : lock, 1.8) })
      before(p, q => { q.poly([[hx - 6, hy - 5], [hx + 6, hy - 5], [hx + 6, hy + 3], [hx + 3, hy + 9], [hx - 3, hy + 9], [hx - 6, hy + 3]], slab(skin, hx - 6, 12)); q.rect(hx - 1, hy + 1, 2, 2, lit(skin, 0.7)); q.rect(hx - 2, hy + 5, 5, 1, lit(skin, 0.45)); q.rect(hx - 2, hy + 7, 4, 2, lock); for (const u of [-1, 1]) q.line(hx + u * 5 - 0.5, hy - 3, hx + u - 0.5, hy - 1, lock) })
    }
    before(p, burnt)
  }, spark(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 42 : 44, s = legs(step), top = 37 + sink(step), hx = cx + (side ? 3 : 0), hy = top - 8, X = (u: number) => cx + e * u, w = [0, 2, 0, -2][step % 4], f = ['#fff3b0', '#ffd84a', '#ff9a2c', '#e8501e'].map(hex), rim = hex('#f07a20'), hot = hex('#fff0a0')
    wisp(p, hx, hy - 12, 13, 6, step, f)
    if (side) { p.rect(hx + 4, hy - 1, 3, 2, hot); bolt(p, [[cx + 22, top + 2 - s], [cx + 28, top + 9 + w], [cx + 20, top + 16 - w], [cx + 12, top + 14 + s]], rim, hot, 1.2, step); bolt(p, [[cx + 22, top + 1 - s], [cx + 28, top - 7 + w], [cx + 34, top - 9]], rim, hot, 1, step); wisp(p, cx + 21, top + 2 - s, 7, 2, step, f); wisp(p, cx + 12, top + 13 + s, 5, 2, step, f); return }
    if (!back) for (const u of [-1, 1]) p.rect(u < 0 ? hx - 5 : hx + 2, hy - 1, 3, 2, hot)
    wisp(p, X(25), top + 1 - s, 9, 3, step, f); wisp(p, X(-24), top + 15 + s, 7, 3, step + 1, f); if (back) { bolt(p, [[X(25), top + 3 - s], [X(31), top + 12 + w], [X(37), top + 9]], rim, hot, 1, step); return }
    bolt(p, [[cx - 23, top + 16 + s], [cx - 12, top + 22 + w], [cx, top + 16 - w], [cx + 12, top + 19 + w], [cx + 22, top + 12], [cx + 25, top + 3 - s]], rim, hot, 1.2, step); bolt(p, [[cx - 24, top + 17 + s], [cx - 31, top + 26 + w], [cx - 25, top + 35], [cx - 34, top + 39 + w]], rim, hot, 1, step)
  } },

  /** A giant of a woodcutter and her blue ox: a dark hat, a long coat with white fur down its edges, pads of cactus on one shoulder, an axe with two blades and a green light in its eye over the other, a log under her arm; and Beau, chewing. */
  bonnyPall: { w: 124, h: 96, body: 44, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 50 : back ? 52 : 72, foot = 94, s = legs(step), d = sink(step), top = foot - 57 + d, hip = top + 24, X = (u: number) => cx + e * u
    const skin = hex('#c48c68'), hair = hex('#372a2a'), hat = hex('#4a453c'), coat = hex('#665038'), dark = hex('#40322a'), fur = hex('#e8dcc4'), shade = hex('#b8a486'), vest = hex('#4c4a40'), boot = hex('#5c4030'), leaf = hex('#77994a'), ox = hex('#4a94ac'), deep = hex('#2f6a84'), cream = hex('#eef0e6'), nose = hex('#d8a48c'), horn = hex('#5c5c66'), steel = hex('#9aa29c'), bark = hex('#6e6a3c')
    const hoofed = (q: Pixels, x: number, x1: number, y: number, lift: number, t: number) => { const f = foot - lift; limb(q, [[x, y], [(x + x1) / 2 + 1, (y + f) / 2], [x1, f - 5]], 9, lit(ox, t), 6); q.rect(x1 - 3, f - 9, 6, 5, lit(cream, t)); q.rect(x1 - 3.5, f - 4, 8, 4, lit(horn, t * 0.8)) }
    // Beau's face from before: a white blaze, a big soft nose, and greens out of both corners of his mouth.
    const beau = (q: Pixels, x: number, y: number) => {
      for (const u of [-1, 1]) { limb(q, [[x + u * 6, y - 9], [x + u * 13, y - 11], [x + u * 15, y - 18]], 4.4, lit(horn, u < 0 ? 1.3 : 1), 2); q.poly([[x + u * 7, y - 7], [x + u * 15, y - 6], [x + u * 16, y - 2], [x + u * 8, y - 2]], u < 0 ? ox : deep) }
      if (back) { q.ellipse(x, y - 4, 9, 9, ball(ox, x, y - 4, 9, 9)); return }
      q.poly([[x - 9, y - 10], [x + 9, y - 10], [x + 9, y], [x + 6, y + 10], [x - 6, y + 10], [x - 9, y]], slab(ox, x - 9, 18)); q.poly([[x - 2, y - 11], [x + 3, y - 11], [x + 2, y], [x + 5, y + 7], [x - 5, y + 7], [x - 2, y]], cream); q.ellipse(x, y + 10, 8, 5.4, ball(nose, x, y + 9, 8, 5)); for (const u of [-4, 3]) q.rect(x + u, y + 8, 2, 2, hex('#7c4c48')); q.rect(x - 4, y + 13, 8, 1, hex('#7c4c48'))
      for (const u of [-1, 1]) { const g = u < 0 ? x - 8 : x + 5; q.rect(g, y - 4, 3, 4, INK); q.rect(g, y - 4, 1, 1, WHITE); q.rect(g - 0.5, y - 5, 4, 1, deep); q.line(x + u * 5, y + 13, x + u * 11, y + 15 + (step % 2), leaf, 2); q.line(x + u * 4, y + 13, x + u * 8, y + 19 - (step % 2), lit(leaf, 1.2), 2) }
    }
    const axe = (q: Pixels, a: Pt, b: Pt) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n, at = (m: number, w: number): Pt => [b[0] + u * m - v * w, b[1] + v * m + u * w]
      bar(q, a, b, 4.4, (x, y) => ((x + y * 2 + 300) % 7 < 2 ? dark : hex('#94805c')))
      for (const g of [-1, 1]) { q.poly([at(-4, g * 4), at(4, g * 4), at(10, g * 15), at(3, g * 18), at(-5, g * 18), at(-11, g * 14)], lit(steel, g < 0 ? 1.1 : 0.84)); q.poly([at(10, g * 15), at(3, g * 18), at(-5, g * 18), at(-11, g * 14), at(-5, g * 15.5), at(3, g * 15.5)], STEEL); const c = at(2, g * 10); q.rect(c[0], c[1], 2, 1, lit(steel, 0.6)) }
      q.ellipse(b[0], b[1], 5.4, 5.4, lit(steel, 0.66)); q.ellipse(b[0], b[1], 3.6, 3.6, hex('#b6f06a'))
    }
    const log = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, b, 9, (x, y) => (Math.round(y * 2 - x * 0.6 + 300) % 7 < 2 ? lit(bark, 0.66) : Math.round(x + 300) % 9 < 2 ? leaf : bark)); q.ellipse(b[0], b[1], 3.6, 4.6, hex('#c8a468')); q.ellipse(b[0], b[1], 1.8, 2.4, hex('#94703c')); bar(q, [a[0] + (b[0] - a[0]) * 0.5, a[1] + (b[1] - a[1]) * 0.5], [a[0] + (b[0] - a[0]) * 0.5 + 2, a[1] - 5], 3, bark, 2) }
    const arm = (q: Pixels, at: Pt[], t: number) => { const [, b, c] = at; limb(q, at, 9, lit(coat, t), 7.4); const m: Pt = [b[0] + (c[0] - b[0]) * 0.62, b[1] + (c[1] - b[1]) * 0.62]; for (let i = 0; i < 6; i++) { const k = i / 5, x = b[0] + (c[0] - b[0]) * k * 0.7, y = b[1] + (c[1] - b[1]) * k * 0.7; q.line(x, y + 3, x - 1 + s * 0.5, y + 7, lit(dark, t * 1.3)) } bar(q, m, [m[0] + (c[0] - b[0]) * 0.14, m[1] + (c[1] - b[1]) * 0.14], 9, lit(dark, t)); q.ellipse(c[0], c[1], 3.8, 3.6, lit(skin, t)); q.rect(c[0] - 2, c[1] + 1, 4, 1, lit(skin, t * 0.7)) }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; limb(q, [[x, hip], [(x + x1) / 2 + (side ? 2 : 0), hip + 15], [x1, f - 6]], 10, lit(vest, t), 8); q.rect(x1 - 5, f - 14, 10, 14, lit(boot, t)); q.rect(x1 - 5.5, f - 15, 11, 3, lit(fur, t)); q.rect(x1 - 5, f - 4, side ? 14 : 10, 4, lit(boot, t * 1.15)); q.rect(x1 - 5, f - 1, side ? 14 : 10, 1, lit(boot, t * 0.55)) }
    const pads = (q: Pixels, x: number, y: number, dir: number) => { for (const [u, v, r] of [[3, 6, 7], [-3, 1, 7], [5, -1, 6]]) before(q, h => { const a = x + dir * u; h.ellipse(a, y + v, r, r * 0.72, ball(leaf, a, y + v, r, r * 0.7)); for (const [i, j] of [[-3, -1], [0, 1], [3, -1], [0, -3]]) h.rect(a + i, y + v + j, 1, 1, hex('#e6eca0')); for (const i of [-4, 0, 4]) h.rect(a + i, y + v - r * 0.72 - 0.5 + Math.abs(i) * 0.3, 1, 1, hex('#e6eca0')) }) }
    const trim = (q: Pixels, at: Pt[], wide = 4) => { at.forEach((a, i) => { if (i) bar(q, at[i - 1], a, wide, (x, y) => ((x * 2 + y * 3 + 300) % 7 < 2 ? shade : fur)) }); at.forEach((a, i) => { if (i) for (let k = 0; k < 1; k += 0.25) { const b = at[i - 1]; q.ellipse(b[0] + (a[0] - b[0]) * k, b[1] + (a[1] - b[1]) * k, wide * 0.6, wide * 0.5, k % 0.5 ? shade : fur) } }) }
    const hide = (t: number): Fill => (x, y) => lit((x + 90) % 7 < 1 ? dark : (x * 3 + y * 2 + 300) % 23 < 2 ? lit(coat, 1.2) : coat, t), hx = cx + (side ? 4 : 0), hy = top - 9
    if (side) {
      // Beau walks at her far side, a head in front.
      const y = foot - 31 + d, bx = 56; for (const [x, m, t] of [[bx - 30, -s, 0.7], [bx + 22, s, 0.7], [bx - 24, s, 1], [bx + 28, -s, 1]]) before(p, q => hoofed(q, x, x + m * 5, y + 6, m > 0 ? 1 : 0, t))
      p.line(bx - 36, y - 6, bx - 40 - s, y + 10, deep, 3); p.ellipse(bx - 40 - s, y + 14, 3, 5, cream)
      before(p, q => { q.poly([[bx - 38, y - 8], [bx - 30, y - 14], [bx + 4, y - 12], [bx + 22, y - 19], [bx + 36, y - 16], [bx + 37, y + 4], [bx + 28, y + 13], [bx - 18, y + 12], [bx - 34, y + 8]], ball(ox, bx, y - 1, 38, 15)); q.poly([[bx + 8, y - 13], [bx + 20, y - 17], [bx + 22, y - 4], [bx + 15, y + 3], [bx + 10, y - 4]], cream); q.ellipse(bx - 31, y - 3, 5, 6, cream) })
      const fx = bx + 42, fy = y - 15 + (step % 2)
      before(p, q => { limb(q, [[fx - 1, fy - 6], [fx + 2, fy - 13], [fx + 9, fy - 15]], 4.4, horn, 2); q.poly([[fx - 9, fy - 7], [fx + 3, fy - 9], [fx + 10, fy - 2], [fx + 18, fy + 6], [fx + 17, fy + 13], [fx + 8, fy + 13], [fx - 5, fy + 9]], ball(ox, fx + 3, fy + 1, 13, 10)); q.poly([[fx + 3, fy - 9], [fx + 10, fy - 2], [fx + 17, fy + 5], [fx + 12, fy + 5], [fx + 4, fy - 3]], cream); q.ellipse(fx + 15, fy + 9, 5.4, 5, ball(nose, fx + 15, fy + 9, 5, 5)); q.rect(fx + 17, fy + 7, 2, 2, hex('#7c4c48')); q.rect(fx + 11, fy + 12, 7, 1, hex('#7c4c48')); q.rect(fx + 3, fy - 1, 3, 4, INK); q.rect(fx + 4, fy - 1, 1, 1, WHITE); q.line(fx + 15, fy + 13, fx + 20, fy + 17, leaf, 2); q.line(fx + 13, fy + 13, fx + 14, fy + 19, lit(leaf, 1.2), 2) })
      before(p, q => q.poly([[fx - 5, fy - 6], [fx - 15, fy - 4], [fx - 14, fy + 1], [fx - 4, fy - 1]], deep))
      before(p, q => log(q, [cx - 16, top + 32], [cx + 24, top + 22])); before(p, q => leg(q, cx - 1, cx - 2 - s * 6, s < 0 ? 1 : 0, 0.75)); before(p, q => leg(q, cx, cx + 1 + s * 6, s > 0 ? 1 : 0, 1))
      before(p, q => { q.poly([[cx - 9, top + 1], [cx + 7, top], [cx + 11, top + 9], [cx + 10, hip], [cx + 12 + s, foot - 14], [cx - 14 - d, foot - 12], [cx - 9, hip]], hide(1)); for (let x = -12; x < 11; x += 3) q.rect(cx + x, foot - 14, 2, 4 + (x & 1), dark); trim(q, [[cx + 8, top + 3], [cx + 10, hip], [cx + 11 + s, foot - 14]]) }); p.rect(cx - 9, hip - 2, 18, 3, dark); p.rect(cx + 2, hip - 2, 4, 3, GOLD)
      before(p, q => axe(q, [cx + 17, top + 17 + s], [cx - 21, top - 2 + s * 0.5])); before(p, q => arm(q, [[cx - 2, top + 6], [cx - 1, top + 19], [cx + 12, top + 15 + s]], 1.15)); before(p, q => trim(q, [[cx - 9, top + 3], [cx - 2, top + 1], [cx + 6, top + 2]], 5))
      before(p, q => { q.poly([[hx - 6, hy - 6], [hx + 7, hy - 6], [hx + 8, hy], [hx + 11, hy + 3], [hx + 8, hy + 5], [hx + 7, hy + 10], [hx - 2, hy + 10], [hx - 6, hy + 4]], skin); q.rect(hx + 5, hy - 1, 2, 3, INK); q.rect(hx + 4, hy - 3, 4, 1, hair); q.rect(hx + 6, hy + 7, 3, 1, lit(skin, 0.55)) }); before(p, q => { for (let i = 0; i < 5; i++) limb(q, [[hx + 1 - i * 2.4, hy - 5], [hx - 2 - i * 2.2, hy + 6], [hx - 3 - i * 2.4 - s, hy + 17 - i * 1.4]], 3.6, i % 2 ? lit(hair, 1.18) : hair, 2.4) })
      before(p, q => stetson(q, hx, hy - 8, 17, 11, 5, hat, dark, true)); return
    }
    const bx = X(-46), by = foot - 31 + d
    const ofBeau = () => {
      for (const u of [-1, 1]) before(p, q => hoofed(q, bx + u * 9, bx + u * 9, by + 6, (u < 0 ? s : -s) > 0 ? 3 : 0, u < 0 ? 1 : 0.8)); if (back) before(p, q => beau(q, bx, by - 15)); before(p, q => { q.ellipse(bx, by, 17, 16, ball(ox, bx, by, 17, 16)); if (back) { q.ellipse(bx - 8, by - 6, 6, 5, cream); q.ellipse(bx + 10, by + 3, 4, 6, cream) } else q.ellipse(bx + 4, by + 9, 9, 6, cream) })
      if (back) before(p, q => { limb(q, [[bx, by - 10], [bx + s, by + 4], [bx + s * 3, by + 12]], 3.4, deep, 2.6); q.ellipse(bx + s * 3, by + 17, 3.2, 5, cream) }); else before(p, q => beau(q, bx, by - 12 + (step % 2)))
    }
    ofBeau()
    const hung = (q: Pixels, t: number) => { const pts: Pt[] = [[cx - 11, top + 2], [cx + 11, top + 2], [cx + 11, hip], [cx + 17 + d, foot - 13], [cx - 17 - d, foot - 13], [cx - 11, hip]]; q.poly(pts, hide(t)); for (let x = -16; x < 16; x += 3) q.rect(cx + x, foot - 13, 2, 3 + ((x + 16) % 2) * 2, dark) }
    if (!back) before(p, q => hung(q, 0.66))
    before(p, q => leg(q, cx - 6, cx - 7, s > 0 ? 3 : 0, back ? 0.85 : 1)); before(p, q => leg(q, cx + 6, cx + 7, s < 0 ? 3 : 0, back ? 1 : 0.85))
    const swing = s * 0.6, grip: Pt = [X(-20), top + 16 + swing], eye: Pt = [X(25), top - 9 + swing]
    if (back) { before(p, q => log(q, [X(10), top + 30], [X(40), top + 37 - s])); before(p, q => arm(q, [[X(11), top + 7], [X(19), top + 18], [X(23), top + 28 - s]], 1.05)); before(p, q => arm(q, [[X(-11), top + 7], [X(-19), top + 20], grip], 0.9)) } else before(p, q => axe(q, grip, eye))
    if (back) before(p, q => { hung(q, 1); q.rect(cx - 11, hip - 2, 22, 3, dark) })
    else {
      before(p, q => { q.poly([[cx - 9, top + 1], [cx + 9, top + 1], [cx + 8, hip + 5], [cx - 8, hip + 5]], slab(vest, cx - 9, 18)); for (const v of [9, 15]) { q.rect(cx - 7, top + v, 14, 2, boot); q.rect(cx - 2, top + v, 3, 2, STEEL) } q.rect(cx - 9, hip - 1, 18, 3, boot); q.rect(cx - 2, hip - 2, 5, 5, GOLD); q.rect(cx - 1, hip - 1, 3, 3, boot); q.poly([[cx - 8, top], [cx + 8, top], [cx + 2, top + 8], [cx - 3, top + 7]], hex('#8c8458')) })
      for (const u of [-1, 1]) before(p, q => { q.poly([[cx + u * 13, top + 2], [cx + u * 7, top + 1], [cx + u * 8, hip], [cx + u * 7 + s, foot - 13], [cx + u * (18 + d), foot - 12], [cx + u * 12, hip]], hide(u < 0 ? 1.1 : 0.9)); trim(q, [[cx + u * 8, top + 3], [cx + u * 8, hip], [cx + u * 7.5 + s, foot - 14]]) })
      before(p, q => log(q, [cx + 8, top + 28], [cx + 41, top + 37 - s])); before(p, q => arm(q, [[cx + 12, top + 8], [cx + 21, top + 20], [cx + 22, top + 30 - s]], 0.95)); before(p, q => { const k = 0.72; bar(q, [grip[0] - 4, grip[1] + 2.5], [grip[0] + (eye[0] - grip[0]) * k, grip[1] + (eye[1] - grip[1]) * k], 4.4, (x, y) => ((x + y * 2 + 300) % 7 < 2 ? dark : hex('#94805c'))) }); before(p, q => arm(q, [[cx - 12, top + 7], [cx - 21, top + 25], grip], 1.12))
    }
    before(p, q => trim(q, [[cx - 14, top + 5], [cx - 7, top + 1], [cx + 7, top + 1], [cx + 14, top + 5]], 5)); if (back) before(p, q => axe(q, grip, eye)); pads(p, X(15), top + 3, e)
    if (!back) before(p, q => { q.poly([[hx - 7, hy - 6], [hx + 7, hy - 6], [hx + 7, hy + 4], [hx + 4, hy + 10], [hx - 4, hy + 10], [hx - 7, hy + 4]], slab(skin, hx - 7, 14)); for (const u of [-5, 3]) { q.rect(hx + u, hy - 1, 2, 3, INK); q.rect(hx + u, hy - 1, 1, 1, WHITE); q.rect(hx + u - (u < 0 ? 1 : 0), hy - 3, 3, 1, hair) } q.rect(hx - 1, hy + 2, 2, 2, lit(skin, 0.75)); q.rect(hx - 2, hy + 6, 5, 1, lit(skin, 0.5)); q.set(hx + 3, hy + 5, lit(skin, 0.5)) })
    before(p, q => { if (back) { orb(q, hx, hy, 9, 9, hair); for (let i = 0; i < 7; i++) limb(q, [[hx - 6 + i * 2, hy - 3], [hx - 8 + i * 2.7, hy + 8], [hx - 9 + i * 3 + s, hy + 13 - (i % 2) * 2]], 3.4, i % 2 ? lit(hair, 1.18) : hair, 2.4) } else for (const u of [-1, 1]) for (let i = 0; i < 3; i++) limb(q, [[hx + u * (8 + i), hy - 5], [hx + u * (9 + i * 1.5), hy + 6], [hx + u * (9 + i * 2.1) + s, hy + 15 - i * 2]], 3, i % 2 ? lit(hair, 1.18) : hair, 2) })
    before(p, q => stetson(q, hx, hy - 8, 18, 12, 5, hat, dark, false))
  }, spark(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), top = 37 + sink(step), x = side ? 29 : back ? 27 : 97, y = side ? top - 2 + s * 0.5 : top - 9 + s * 0.6
    p.rect(x - 1, y - 1, 2, 2, WHITE); const a = step * 0.8; for (const k of [0, 2.1, 4.2]) p.set(x + Math.cos(a + k) * 4.4, y + Math.sin(a + k) * 4.4, hex('#e4ffb0'))
  } },
} satisfies Record<string, Beast>
