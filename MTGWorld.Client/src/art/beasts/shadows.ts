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
/** Something in front of what is painted already, with a dark edge where the two meet; `flip` turns it left for right, for the view from behind. */
const before = (p: Pixels, draw: (q: Pixels) => void, flip = false) => {
  let own = new Pixels(p.w, p.h)
  draw(own); if (flip) own = own.mirror()
  const q = new Pixels(p.w, p.h); q.data.set(own.data); q.outline()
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
/** A lock of hair or a feeler along a curve, from one thickness to another. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB) => { const c = curve(at); c.forEach(([x, y], i) => { const r = Math.max(0.6, (wide + ((end - wide) * i) / (c.length - 1)) / 2); p.ellipse(x, y, r, r, f) }) }
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The torn lower edge of a cloth from right to left: `n` tatters, each as long as it likes. */
const torn = (r: number, l: number, y: number, deep: number, n: number, a: number): Pt[] => Array.from({ length: n * 2 + 1 }, (_, i): Pt => [r + ((l - r) * i) / (n * 2), i % 2 ? y - deep * (0.6 + 0.4 * Math.sin(i * 2.7)) : y - deep * 0.35 * (1 + Math.sin(i * 1.9 + a))])
/** A chain: rings seen flat and on edge by turns. */
const chain = (p: Pixels, at: Pt[], f: RGB) => {
  const c = curve(at, 24), hi = lit(f, 1.5), lo = lit(f, 0.6); let far = 9, flat = false
  for (let i = 1; i < c.length; i++) {
    far += Math.hypot(c[i][0] - c[i - 1][0], c[i][1] - c[i - 1][1]); if (far < 3.6) continue
    far = 0; flat = !flat; const x = Math.round(c[i][0]), y = Math.round(c[i][1]), n = c[Math.min(c.length - 1, i + 3)], m = c[Math.max(0, i - 3)], level = Math.abs(n[0] - m[0]) > Math.abs(n[1] - m[1])
    if (flat) { p.rect(x - 2, y - 2, 5, 5, (u, v) => (Math.abs(u - x) === 2 && Math.abs(v - y) === 2 ? null : v < y || u < x ? hi : f)); p.rect(x, y, 1, 1, INK) } else if (level) { p.rect(x - 2, y - 1, 5, 1, hi); p.rect(x - 2, y, 5, 1, lo) } else { p.rect(x - 1, y - 2, 1, 5, hi); p.rect(x, y - 2, 1, 5, lo) }
  }
}
/** A three-cornered hat around a head whose crown is at x and y, its brim pinned up with a bright edge. */
const tricorn = (q: Pixels, view: string, x: number, y: number, hi: RGB, f: RGB, lo: RGB, trim: RGB, wide = 1) => {
  const P = (pts: Pt[]) => pts.map(([u, v]): Pt => [x + u * wide, y + v]), edge = (pts: Pt[]) => { const c = P(pts); for (let i = 0; i + 1 < c.length; i++) q.line(c[i][0] - 0.5, c[i][1], c[i + 1][0] - 0.5, c[i + 1][1], trim, 2) }
  if (view === 'side') {
    q.poly(P([[-9, -4], [-9, -11], [-4, -15], [4, -15], [9, -11], [10, -3]]), round(x, y - 9, 10, 8, hi, f, lo))
    q.poly(P([[-21, -9], [-14, -11], [-5, -6], [5, -6], [14, -7], [23, 1], [12, 3], [-8, 3], [-16, -2]]), round(x, y - 2, 22, 8, hi, f, lo)); edge([[-21, -9], [-14, -11], [-5, -6], [5, -6], [14, -7], [22, 0]]); return
  }
  q.poly(P([[-10, -5], [-9, -12], [-4, -16], [4, -16], [9, -12], [10, -5]]), round(x, y - 9, 11, 9, hi, f, lo))
  if (view === 'back') { q.poly(P([[-24, -10], [-12, -9], [0, -11], [12, -9], [24, -10], [14, 2], [-14, 2]]), round(x, y - 4, 24, 8, hi, f, lo)); edge([[-24, -10], [-12, -9], [0, -11], [12, -9], [23, -10]]); return }
  q.poly(P([[-24, -12], [-12, -9], [0, -4], [12, -9], [24, -12], [14, 1], [4, 3], [-4, 3], [-14, 1]]), round(x, y - 4, 24, 8, hi, f, lo)); edge([[-24, -12], [-12, -9], [0, -4], [12, -9], [23, -12]]); q.line(x, y - 2, x, y + 2, lo)
}

/** Where the two lanterns of Rattlechains hang, seen one way or another. */
const LAMPS = (view: string, step: number): Pt[] => { const w = [0, 1, 0, -1][step % 4], at: Pt[] = view === 'side' ? [[16, 24 + w], [99, 15 - w]] : [[12, 20 + w], [98, 15 - w]]; return view === 'back' ? at.map(([x, y]): Pt => [112 - x, y]) : at }

/** Shadows over Innistrad. */
export const SHADOWS = {
  /** A ghost that is mostly a dark torn cloak with a hood as wide as a hat, a cold blue face low in the shadow of it and two long blue hands that reach and claw; rusty chains wind all about it, with a lit lantern swinging at either end. */
  rattlechains: { w: 112, h: 96, body: 46, flies: true, glow: 0.22, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 56, a = (step * Math.PI) / 2, w = [0, 2, 0, -2][step % 4], d = [0, 1, 2, 1][step % 4]
    const cloak = hex('#3d2e30'), high = hex('#6e5448'), low = hex('#1f171d'), rust = hex('#8a4f35'), ghost = hex('#86dfe6'), pale = hex('#d6fbff'), deep = hex('#3c93a6'), iron = hex('#666a78')
    const L = (draw: (q: Pixels) => void) => before(p, draw, back)
    const weave = (x: number, half: number, f: (u: number, v: number) => RGB): Fill => (u, v) => { const k = Math.sin((u - x) * 0.55 + Math.sin(v * 0.12 + a) * 0.8); return k > 0.82 && v > 46 ? (u > x + half * 0.45 ? rust : high) : k < -0.72 ? low : f(u, v) }
    // A hand with four long claws and a thumb; the fingers bend down at the ends and never stop working.
    const claw = (q: Pixels, x: number, y: number, dir: number, t: number) => {
      const g = (k: number) => Math.sin(a + k * 1.3) * 1.3
      for (const [i, [u, v]] of ([[13, -11], [18, -5], [18, 3], [12, 9]] as Pt[]).entries()) { const c: Pt[] = [[x, y], [x + dir * u * 0.6, y + v * 0.9 - 1], [x + dir * u, y + v + 1 + g(i)], [x + dir * (u + 0.5), y + v + 6 + g(i)]]; rope(q, c, 3.2, 1.2, lit(i % 2 ? ghost : pale, t)) }
      rope(q, [[x - dir, y + 2], [x + dir * 3, y + 7], [x + dir * 4, y + 12]], 3, 1.2, lit(ghost, t)); q.ellipse(x, y, 5, 4.6, round(x, y, 5, 5, lit(pale, t), lit(ghost, t), lit(deep, t)))
    }
    const arm = (at: Pt[], dir: number, t = 1) => { L(q => { const [, m, h] = at; limb(q, [m, h], 7.5, round(h[0], h[1], 12, 6, lit(pale, t), lit(ghost, t), lit(deep, t)), 5); claw(q, h[0], h[1], dir, t) }); L(q => { const [s, m] = at; limb(q, [s, m], 13, round((s[0] + m[0]) / 2, m[1] - 2, 12, 9, lit(high, t), lit(cloak, t), lit(low, t)), 12); q.poly([[m[0] - 6, m[1]], [m[0] + 6, m[1]], [m[0] + 7, m[1] + 9 + w * 0.5], [m[0] + 3, m[1] + 6], [m[0], m[1] + 14 + w], [m[0] - 3, m[1] + 7], [m[0] - 7, m[1] + 10]], lit(cloak, t)) }) }
    const lamps = LAMPS(side ? 'side' : 'front', step), lamp = ([x, y]: Pt) => L(q => {
      const dark = hex('#3a3026'), brass = hex('#8d6c3c'); q.rect(x - 1, y - 12, 3, 4, brass); q.poly([[x - 3, y - 9], [x + 3, y - 9], [x + 8, y - 4], [x - 8, y - 4]], dark); q.rect(x - 7, y - 4, 14, 1, brass)
      q.poly([[x - 7, y - 3], [x + 7, y - 3], [x + 5, y + 9], [x - 5, y + 9]], dark); q.poly([[x - 5, y - 2], [x - 1, y - 2], [x - 1, y + 8], [x - 4, y + 8]], hex('#ffb43a')); q.poly([[x + 1, y - 2], [x + 5, y - 2], [x + 4, y + 8], [x + 1, y + 8]], hex('#ffb43a')); q.rect(x - 6, y + 9, 12, 2, brass); q.rect(x - 2, y + 11, 4, 2, dark)
    })
    const robe = (x: number, l: number, r: number, t = 1) => L(q => q.poly([[x - 15, 36 + d], [x + 15, 36 + d], [x + 20, 50 + d], [x + r, 74], ...torn(x + r + w, x + l + w, 93, 15, 7, a), [x + l, 74], [x - 19, 50 + d]], (u, v) => { const f = weave(x, 24, round(x, 58, 30, 34, high, cloak, low)); const c = typeof f === 'function' ? f(u, v) : f; return c && lit(c, t) }))
    const wisps = (x: number) => { for (const [i, u] of [-16, -5, 7, 17].entries()) rope(p, [[x + u, 70], [x + u + 2 - w, 80], [x + u - 2 + w, 91 - (i % 2) * 3]], 7, 1.5, i % 2 ? deep : ghost) }
    if (side) {
      const x = 48
      L(q => chain(q, [lamps[1], [95, 32], [84, 44 + w], [70, 52], [52, 58]], iron)); L(q => chain(q, [[16, 12], [26, 6 + w], [34, 18], [42, 34]], iron))
      wisps(x - 4); arm([[x + 4, 42 + d], [x + 20, 42 + d], [x + 34, 34 + d + w * 0.6]], 1, 0.78)
      // The cloak streams out behind in long rags.
      L(q => q.poly([[x - 2, 36 + d], [x - 16, 40 + d], [x - 32, 46 + w], [x - 26, 51], [x - 41, 58 + w], [x - 28, 61], [x - 38, 72 - w], [x - 24, 70], [x - 28, 83 + w], [x - 10, 76], [x + 4, 60]], (u, v) => (Math.sin(v * 0.6 + u * 0.15) > 0.6 ? rust : Math.sin(v * 0.6 + u * 0.15) < -0.5 ? low : cloak)))
      robe(x, -23, 17)
      const hx = x + 6, hy = 29 + d
      L(q => { q.ellipse(hx + 3, hy + 1, 12, 13, hex('#120e18')); q.poly([[hx + 6, hy - 5], [hx + 13, hy - 4], [hx + 18, hy + 3], [hx + 14, hy + 5], [hx + 14, hy + 10], [hx + 8, hy + 12], [hx + 4, hy + 6]], (_, v) => (v < hy - 2 ? hex('#24606e') : v < hy ? deep : ghost)); q.rect(hx + 10, hy, 4, 3, INK); q.rect(hx + 11, hy, 2, 2, WHITE); q.line(hx + 9, hy + 8, hx + 13, hy + 7, INK) })
      L(q => { q.poly([[hx - 35, hy - 3 + w], [hx - 23, hy - 5], [hx - 30, hy - 14 + w], [hx - 15, hy - 13], [hx - 9, hy - 22], [hx + 1, hy - 26], [hx + 10, hy - 22], [hx + 16, hy - 14], [hx + 21, hy - 5], [hx + 15, hy - 7], [hx + 11, hy - 6], [hx + 7, hy + 1], [hx + 7, hy + 9], [hx + 10, hy + 15], [hx + 3, hy + 15], [hx - 2, hy + 20], [hx - 9, hy + 15], [hx - 17, hy + 19 + w * 0.5], [hx - 16, hy + 8], [hx - 29, hy + 9 + w], [hx - 20, hy + 2]], round(hx - 2, hy - 6, 22, 18, high, cloak, low)); q.line(hx - 5, hy - 19, hx - 10, hy - 2, low, 2); q.line(hx + 3, hy - 22, hx + 3, hy - 7, low) })
      L(q => chain(q, [[x - 20, 67], [x - 6, 72 + w], [x + 10, 66], [x + 18, 54]], iron)); arm([[x - 1, 46 + d], [x + 12, 56 + d], [x + 28, 54 + d - w * 0.6]], 1); for (const l of lamps) lamp(l); return
    }
    L(q => chain(q, [[11, 9], [20, 7 + w], [30, 16], [38, 34]], iron)); L(q => chain(q, [[98, 26], [97, 42 - w], [88, 54], [76, 62]], iron))
    wisps(cx)
    if (back) { arm([[cx + 13, 44 + d], [cx + 4, 56 + d], [cx - 10, 60 + d]], -1, 0.8); arm([[cx - 14, 46 + d], [cx - 24, 49 + d], [cx - 35, 45 + d + w * 0.6]], -1, 0.9) }
    L(q => q.poly([[cx + 8, 36 + d], [cx + 24, 36 + d], [cx + 42, 42 + w], [cx + 33, 47], [cx + 46, 56 - w], [cx + 34, 58], [cx + 42, 71 + w], [cx + 29, 70], [cx + 30, 82 - w], [cx + 16, 78]], (u, v) => (Math.sin(v * 0.5 - u * 0.2) > 0.6 ? rust : Math.sin(v * 0.5 - u * 0.2) < -0.5 ? low : cloak)))
    robe(cx, -24, 24)
    const hx = cx - 1, hy = 30 + d
    if (!back) L(q => { q.ellipse(hx, hy + 2, 13, 15, hex('#120e18')); q.poly([[hx - 8, hy - 2], [hx - 3, hy - 4], [hx + 3, hy - 4], [hx + 8, hy - 2], [hx + 9, hy + 5], [hx + 5, hy + 12], [hx, hy + 15], [hx - 5, hy + 12], [hx - 9, hy + 5]], (u, v) => (v < hy - 1 ? hex('#24606e') : v < hy + 1 || u > hx + 4 ? deep : ghost)); for (const u of [-1, 1]) { q.poly([[hx + u * 7, hy], [hx + u * 2, hy + 2], [hx + u * 2, hy + 6], [hx + u * 6, hy + 6]], INK); q.rect(hx + u * 4.5 - 1, hy + 2, 2, 3, WHITE) } q.line(hx - 4, hy + 10, hx + 3, hy + 10, INK); q.rect(hx - 1, hy + 11, 2, 2, INK) })
    L(q => {
      const fore: Pt[] = back ? [[hx + 9, hy + 20], [hx, hy + 17], [hx - 9, hy + 21]] : [[hx + 11, hy + 16], [hx + 12, hy + 4], [hx + 9, hy - 6], [hx + 2, hy - 11], [hx - 5, hy - 8], [hx - 11, hy], [hx - 11, hy + 9], [hx - 9, hy + 16]]
      q.poly([[hx - 19, hy + 15], [hx - 24, hy + 19 + w * 0.5], [hx - 23, hy + 9], [hx - 33, hy + 9 + w], [hx - 24, hy + 2], [hx - 35, hy - 3 + w], [hx - 19, hy - 7], [hx - 14, hy - 17], [hx - 5, hy - 24], [hx + 5, hy - 27], [hx + 9, hy - 22], [hx + 15, hy - 14], [hx + 18, hy - 4], [hx + 34, hy - 4 - w], [hx + 25, hy + 3], [hx + 33, hy + 9 - w], [hx + 22, hy + 10], [hx + 24, hy + 19 - w * 0.5], [hx + 18, hy + 15], ...fore], round(hx, hy - (back ? 4 : 8), 24, back ? 25 : 17, high, cloak, low))
      q.line(hx - 5, hy - 20, hx - 14, hy - 6, low, 2); q.line(hx - 14, hy - 5, hx - 16, hy + 10, low); q.line(hx + 7, hy - 20, hx + 14, hy - 4, low, 2); q.line(hx - 17, hy - 3, hx - 30, hy - 2 + w, low); q.line(hx + 18, hy, hx + 29, hy - 2 - w, low)
    })
    L(q => chain(q, back ? [[cx - 20, 54], [cx - 4, 64 + w], [cx + 12, 60], [cx + 22, 50]] : [[cx - 23, 72], [cx - 6, 80 + w], [cx + 12, 72], [cx + 23, 58]], iron)); if (back) L(q => chain(q, [[cx - 22, 74], [cx - 4, 82 + w], [cx + 12, 76], [cx + 23, 64]], iron))
    if (!back) { arm([[cx - 14, 46 + d], [cx - 24, 49 + d], [cx - 35, 45 + d + w * 0.6]], -1); arm([[cx + 15, 45 + d], [cx + 8, 58 + d], [cx - 7, 60 + d - w * 0.6]], -1) }
    for (const l of lamps) lamp(l)
  }, spark(p, view, step) {
    for (const [x, y] of LAMPS(view, step)) { const t = step % 2; for (const u of [-3, 2]) { p.rect(x + u - (view === 'back' ? 1 : 0), y + 1 - t, 2, 6 + t, hex('#fff3b0')) } }
    for (let i = 0; i < 7; i++) { const x = (i * 37 + 9 + step * 2) % 108 + 2, y = 90 - ((i * 23 + step * 4) % 60); if (!p.solid(x, y)) p.set(x, y, i % 2 ? hex('#86dfe6') : hex('#a79be8')) }
  } },

  /** A dead man come down the aisle with all the light of the church window behind him: a dark shape, stooped and in rags, with lank long hair, a burning edge all round, one hand hanging in a claw and a long spade dragged along in the other. */
  relentlessDead: { w: 84, h: 90, body: 45, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 42, foot = 88, s = legs(step), d = sink(step) * 2, w = [0, 1.5, 0, -1.5][step % 4], a = (step * Math.PI) / 2
    const warm = (c: string) => (back ? mix(hex(c), hex('#ff9a30'), 0.28) : hex(c)), rag = warm('#6b3c26'), ragHi = warm('#a35f30'), ragLo = warm('#38201c'), skin = warm('#8c6a4c'), skinHi = warm('#bb9364'), skinLo = warm('#523628'), hair = hex('#3a2420'), hairHi = hex('#74462c'), wood = hex('#9a6a3a'), steel = hex('#a79a8c'), bone = hex('#f0dcae')
    const L = (draw: (q: Pixels) => void) => before(p, draw, back)
    const cloth = (x: number, y: number, rx: number, ry: number): Fill => { const f = round(x, y, rx, ry, ragHi, rag, ragLo); return (u, v) => ((u * 5 + v * 3 + 300) % 23 < 2 ? ragLo : f(u, v)) }
    const flesh = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, skinHi, skin, skinLo)
    const leg = (hip: Pt, knee: Pt, x: number, lift: number, toe: number, t: number) => L(q => { const f = foot - lift; limb(q, [knee, [x, f - 4]], 6, lit(skin, t), 5); q.rect(x - 3 + Math.min(0, toe), f - 4, 6 + Math.abs(toe), 4, lit(skinLo, t * 1.25)); limb(q, [hip, knee], 10, lit(rag, t), 9); q.poly([[knee[0] - 5, knee[1]], [knee[0] + 5, knee[1]], [knee[0] + 6, knee[1] + 10], [knee[0] + 2, knee[1] + 6], [knee[0] - 1, knee[1] + 11], [knee[0] - 3, knee[1] + 6], [knee[0] - 6, knee[1] + 8]], lit(rag, t)) })
    const claw = (q: Pixels, x: number, y: number, dir: number) => { q.ellipse(x, y, 4.4, 4.2, flesh(x, y, 5, 5)); for (const [u, v] of [[-3, 9], [0, 11], [3, 10], [6, 6]]) { rope(q, [[x + dir * u * 0.6, y + 1], [x + dir * u * 1.2, y + v * 0.6], [x + dir * u, y + v + (u === 0 ? w * 0.5 : 0)]], 2.6, 1.4, skin) } }
    const sleeve = (q: Pixels, at: Pt[]) => { limb(q, at, 9.5, cloth(at[0][0], at[0][1] + 6, 8, 12), 8); const [x, y] = at[at.length - 1]; q.poly([[x - 5, y - 1], [x + 5, y - 1], [x + 7, y + 8], [x + 3, y + 5], [x + 1, y + 13 + w * 0.5], [x - 2, y + 6], [x - 6, y + 11]], rag) }
    const spade = (top: Pt, end: Pt, dir: number) => L(q => {
      bar(q, top, end, 3, wood); const n = Math.hypot(end[0] - top[0], end[1] - top[1]), ux = (end[0] - top[0]) / n, uy = (end[1] - top[1]) / n, at = (l: number, v: number): Pt => [end[0] - ux * l - uy * v * dir, end[1] - uy * l + ux * v * dir]
      q.poly([at(8, 1), at(12, -7), at(16, -12), at(5, -12), at(-4, -7), at(-3, 1)], steel); const e = [at(16, -12), at(10, -13.5), at(4, -12.5), at(-4, -7)]; for (let i = 0; i < 3; i++) q.line(e[i][0], e[i][1], e[i + 1][0], e[i + 1][1], bone, 2); q.poly([at(8, 1), at(8, 4), at(-2, 4), at(-2, 1)], lit(steel, 0.7))
    })
    const mane = (q: Pixels, locks: Pt[][], t = 1) => locks.forEach((l, i) => rope(q, l, 4.2, 1.3, lit(i % 3 === 1 ? hairHi : hair, t)))
    const skirt = (x: number, half: number) => L(q => q.poly([[x - half, 52 + d], [x + half, 52 + d], ...torn(x + half + 4, x - half - 4, 74 + d, 11, 5, a)], cloth(x, 62 + d, half + 4, 12)))
    if (side) {
      const x = 40, hx = x + 11, hy = 25 + d
      leg([x - 1, 56 + d], [x + 2 - s * 6, 69 + d * 0.5], x - s * 11, s < 0 ? 3 : 0, 4, 0.7)
      L(q => { sleeve(q, [[x + 6, 41 + d], [x + 15, 50 + d]]); limb(q, [[x + 15, 50 + d], [x + 22 - w, 58 + d]], 5, skinLo); claw(q, x + 23 - w, 59 + d, 1) })
      leg([x - 2, 56 + d], [x + 2 + s * 6, 69 + d * 0.5], x - 1 + s * 11, s > 0 ? 3 : 0, 4, 1); skirt(x - 1, 9)
      // Bent well forward from the hips.
      L(q => { q.poly([[x - 10, 56 + d], [x - 13, 44 + d], [x - 7, 35 + d], [x + 5, 33 + d], [x + 11, 40 + d], [x + 9, 56 + d]], cloth(x - 2, 46 + d, 13, 13)); for (const v of [45, 49, 53]) q.line(x + 4, v + d, x + 9, v - 1 + d, skinHi) })
      L(q => mane(q, [[[hx - 6, hy - 6], [hx - 12, hy + 4], [hx - 13, hy + 16], [hx - 16 - w, hy + 25]], [[hx - 4, hy - 4], [hx - 9, hy + 6], [hx - 9, hy + 17], [hx - 11 - w, hy + 28]]]))
      L(q => { q.ellipse(hx, hy, 9, 10, flesh(hx, hy - 1, 10, 11)); q.poly([[hx + 5, hy - 4], [hx + 9, hy - 2], [hx + 12, hy + 3], [hx + 9, hy + 4], [hx + 9, hy + 7], [hx + 5, hy + 7]], skinHi); q.poly([[hx + 1, hy + 6], [hx + 9, hy + 11 + d * 0.5], [hx + 6, hy + 15 + d * 0.5], [hx - 2, hy + 10]], skin); q.poly([[hx + 3, hy + 6], [hx + 9, hy + 6], [hx + 8, hy + 11 + d * 0.5]], INK); q.rect(hx + 7, hy + 6, 1, 2, bone); q.rect(hx + 5, hy + 6, 1, 2, bone); q.rect(hx + 3, hy - 2, 5, 5, INK); q.rect(hx + 5, hy - 1, 2, 2, hex('#ffd25a')) })
      L(q => mane(q, [[[hx - 2, hy - 9], [hx - 8, hy - 4], [hx - 8, hy + 8], [hx - 7 - w, hy + 21]], [[hx, hy - 9], [hx - 4, hy], [hx - 4, hy + 10], [hx - 2 - w, hy + 20]], [[hx - 4, hy - 9], [hx + 4, hy - 10], [hx + 8, hy - 6], [hx + 6, hy + 1]], [[hx - 3, hy - 9], [hx + 2, hy - 8], [hx + 1, hy + 4], [hx + 2 - w, hy + 16]]]))
      spade([x - 1, 46 + d], [x - 25 - s * 2, 82], -1); L(q => { limb(q, [[x - 4, 52 + d], [x - 8 - s, 61 + d]], 5.5, skin); q.ellipse(x - 9 - s, 62 + d, 4, 3.6, flesh(x - 9, 62 + d, 5, 5)) }); L(q => { q.poly([[x - 12, 36 + d], [x - 2, 32 + d], [x + 6, 37 + d], [x + 4, 46 + d], [x + 1, 43 + d], [x - 2, 50 + d], [x - 5, 44 + d], [x - 10, 47 + d]], cloth(x - 2, 40 + d, 10, 8)); sleeve(q, [[x - 2, 42 + d], [x - 4, 49 + d]]) })
    } else {
      const hx = cx + 2, hy = 24 + d
      const armed = () => { spade([cx + 15, 44 + d], [cx + 29 + s, 84], -1); L(q => { limb(q, [[cx + 14, 42 + d], [cx + 19, 52 + d], [cx + 20 + s, 61 + d]], 6, flesh(cx + 17, 50 + d, 7, 12), 5); q.ellipse(cx + 21 + s, 62 + d, 4.4, 4, flesh(cx + 21, 62 + d, 5, 5)); for (const v of [60, 62, 64]) q.rect(cx + 19 + s, v + d, 5, 1, skinLo) }) }
      const loose = () => L(q => { limb(q, [[cx - 20, 52 + d], [cx - 21 - w * 0.6, 62 + d]], 5, skin); claw(q, cx - 21 - w * 0.6, 64 + d, 1); sleeve(q, [[cx - 12, 41 + d], [cx - 20, 52 + d]]) })
      if (back) { armed(); loose() }
      leg([cx - 5, 57 + d], [cx - 9, 70 + d * 0.5 - (s > 0 ? 2 : 0)], cx - 11, s > 0 ? 4 : 0, -2, back ? 0.85 : 1); leg([cx + 5, 57 + d], [cx + 8, 70 + d * 0.5 - (s < 0 ? 2 : 0)], cx + 10, s < 0 ? 4 : 0, 2, 0.85)
      skirt(cx, 11)
      L(q => { q.poly([[cx - 13, 37 + d], [cx + 13, 36 + d], [cx + 9, 56 + d], [cx - 10, 56 + d]], cloth(cx, 46 + d, 13, 13)); if (!back) { q.poly([[cx - 3, 39 + d], [cx + 8, 38 + d], [cx + 6, 53 + d], [cx + 1, 50 + d], [cx - 1, 54 + d]], skinLo); for (const v of [42, 45, 48]) q.line(cx - 1, v + d, cx + 6, v - 1 + d, skinHi) } q.rect(cx - 10, 55 + d, 20, 2, ragLo) })
      if (!back) { armed(); loose() }
      // Scraps of a collar that stand off the shoulders.
      L(q => { for (const u of [-1, 1]) q.poly([[cx + u * 2, 34 + d], [cx + u * 12, 34 + d], [cx + u * 19, 41 + d], [cx + u * 15, 42 + d], [cx + u * 16, 48 + d], [cx + u * 11, 43 + d], [cx + u * 9, 48 + d], [cx + u * 5, 42 + d]], cloth(cx, 40 + d, 19, 8)) })
      if (!back) L(q => {
        q.ellipse(hx, hy, 9, 11, flesh(hx, hy, 10, 12)); q.poly([[hx - 6, hy + 6], [hx + 6, hy + 6], [hx + 4, hy + 15 + d * 0.5], [hx - 4, hy + 15 + d * 0.5]], skin); q.poly([[hx - 4, hy + 6], [hx + 4, hy + 6], [hx + 3, hy + 12 + d * 0.5], [hx - 3, hy + 12 + d * 0.5]], INK); for (const u of [-3, 0, 2]) q.rect(hx + u, hy + 6, 1, 2, bone); q.rect(hx - 1, hy + 11 + d * 0.5, 1, 1, bone)
        for (const u of [-1, 1]) { q.ellipse(hx + u * 4.5, hy, 3, 3.2, INK); q.rect(hx + u * 4.5 - 1, hy, 2, 2, hex('#ffd25a')) } q.rect(hx - 1, hy + 3, 2, 2, skinLo)
      })
      L(q => {
        if (back) q.ellipse(hx, hy, 10, 12, round(hx, hy, 10, 12, hairHi, hair, hex('#241618')))
        mane(q, back ? [-9, -6, -3, 0, 3, 6, 9].map((u, i): Pt[] => [[hx + u * 0.3, hy - 10], [hx + u, hy - 2], [hx + u * 1.1, hy + 12], [hx + u * 1.2 + w, hy + 22 + (i * 5) % 7]]) : [[[hx - 1, hy - 11], [hx - 6, hy - 8], [hx - 9, hy + 1], [hx - 12, hy + 11], [hx - 9 + w, hy + 24]], [[hx + 1, hy - 11], [hx - 5, hy - 7], [hx - 7, hy + 4], [hx - 15 + w, hy + 17]], [[hx + 1, hy - 12], [hx + 6, hy - 9], [hx + 9, hy], [hx + 10, hy + 8], [hx + 14 + w, hy + 16]], [[hx + 1, hy - 10], [hx + 7, hy - 7], [hx + 8, hy + 6], [hx + 8 + w, hy + 23]], [[hx + 1, hy - 10], [hx - 2, hy - 6], [hx - 1, hy + 1], [hx - 2, hy + 7]], [[hx - 4, hy - 9], [hx, hy - 12], [hx + 4, hy - 9]], [[hx + 1, hy - 12], [hx - 4, hy - 13], [hx - 8, hy - 10]]])
      })
    }
    // The light behind him, along every edge.
    const on = (x: number, y: number) => p.solid(x, y), edge: [number, number, RGB][] = []
    for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (on(x, y) && y < foot - 3 && ((!on(x - 1, y) && !on(x - 3, y)) || (!on(x + 1, y) && !on(x + 3, y)) || (!on(x, y - 1) && !on(x, y - 4)))) edge.push([x, y, y < 36 ? hex('#ffe08a') : y < 64 ? hex('#ffb648') : hex('#e07a2c')])
    for (const [x, y, c] of edge) p.set(x, y, c)
  }, spark(p, _, step) {
    // Motes of dust in the light.
    for (let i = 0; i < 9; i++) { const x = (i * 31 + 5) % 80 + 2, y = (i * 47 + 88 - step * 3) % 80 + 4; if (!p.solid(x, y) && !p.solid(x + 1, y)) p.set(x, y, i % 2 ? hex('#ffcf6a') : hex('#f08a3c')) }
  }, glow: 0.12 },

  /** A hunter down on one knee over a trail: a tricorn of old gold with brass edges, long black hair, studded dark leather and battered silver at the shoulder; one sword is held up behind and the other points along the ground to where it went. */
  tirelessTracker: { w: 116, h: 80, body: 44, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 58, s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4]
    const gold = hex('#63552c'), goldHi = hex('#9a8442'), goldLo = hex('#352c1c'), brass = hex('#f2c84e'), skin = hex('#eebf9a'), shade = hex('#b97c60'), hair = hex('#221c2c'), sheen = hex('#4b4468'), coat = hex('#4b3d4c'), coatHi = hex('#75647a'), coatLo = hex('#2a2230'), hide = hex('#8a5c3c'), hideHi = hex('#bb8a58'), hideLo = hex('#543525'), steel = hex('#dfe4f4'), violet = hex('#a79cd0'), silver = hex('#b6b4c4'), pants = hex('#a08a6c')
    const L = (draw: (q: Pixels) => void) => before(p, draw, back)
    const leather = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, hideHi, hide, hideLo)
    const studs = (x: number, y: number, rx: number, ry: number): Fill => { const f = round(x, y, rx, ry, coatHi, coat, coatLo); return (u, v) => { const r = Math.floor((v + 40) / 3); return (v + 40) % 3 < 1 && (Math.floor(u) + (r % 2) * 2) % 4 === 0 ? violet : f(u, v) } }
    const sword = (x: number, y: number, tx: number, ty: number) => L(q => {
      const n = Math.hypot(tx - x, ty - y), ux = (tx - x) / n, uy = (ty - y) / n, at = (l: number, v = 0): Pt => [x + ux * l - uy * v, y + uy * l + ux * v]
      q.poly([at(4, -2.6), at(n - 9, -2.2), at(n), at(n - 9, 2.2), at(4, 2.6)], (u, v) => ((u + 0.5 - x) * -uy + (v + 0.5 - y) * ux > 0.3 ? violet : steel)); bar(q, at(5), at(n - 10), 1, WHITE)
      bar(q, at(-8), at(4), 3, coatLo); bar(q, at(-10), at(-7), 4.5, silver); bar(q, at(4, -7), at(4, 7), 3, silver); bar(q, at(6, -7), at(6, -5), 3, silver); bar(q, at(6, 5), at(6, 7), 3, silver)
    })
    const fist = (x: number, y: number) => L(q => { q.ellipse(x, y, 4.2, 4, round(x, y, 5, 5, lit(skin, 1.15), skin, shade)); for (const v of [-1, 1]) q.rect(x - 1, y + v, 4, 1, shade) })
    const sleeve = (at: Pt[], wide = 8.5) => L(q => { const [a, b, c] = at; limb(q, [b, c], 7, leather(b[0], b[1], 8, 8), 6); for (const t of [0.35, 0.7]) { const x = b[0] + (c[0] - b[0]) * t, y = b[1] + (c[1] - b[1]) * t, n = Math.hypot(c[0] - b[0], c[1] - b[1]), u = -(c[1] - b[1]) / n, v = (c[0] - b[0]) / n; bar(q, [x - u * 3.5, y - v * 3.5], [x + u * 3.5, y + v * 3.5], 1.6, hideLo) } limb(q, [a, b], wide, studs(a[0], a[1] + 3, 9, 9), wide - 1) })
    const guard = (x: number, y: number, dir: number) => L(q => { q.poly([[x - dir * 6, y - 4], [x + dir * 3, y - 6], [x + dir * 9, y], [x + dir * 9, y + 7], [x, y + 5], [x - dir * 5, y + 3]], round(x, y, 9, 7, WHITE, silver, hex('#6d6a80'))); q.line(x - dir * 4, y + 2, x + dir * 8, y + 4, hex('#6d6a80')); q.rect(x + dir * 3, y - 2, 2, 2, hideLo) })
    const boot = (hip: Pt, knee: Pt, heel: Pt, toe: number) => L(q => { limb(q, [knee, heel], 7.5, leather(knee[0], knee[1] + 7, 8, 12), 6); q.poly([[heel[0] - 4, heel[1]], [heel[0] + 4, heel[1]], [heel[0] + 4 + Math.max(0, toe), heel[1] + 4], [heel[0] - 4 + Math.min(0, toe), heel[1] + 4]], hideLo); limb(q, [hip, knee], 10.5, round((hip[0] + knee[0]) / 2, (hip[1] + knee[1]) / 2, 12, 7, lit(pants, 1.25), pants, lit(pants, 0.6)), 9); q.ellipse(knee[0], knee[1], 4.5, 4.5, leather(knee[0], knee[1], 5, 5)); q.rect(knee[0] - 1, knee[1] - 1, 2, 2, silver) })
    const sheath = (x: number, y: number, u: number, v: number) => L(q => { bar(q, [x, y], [u, v], 4, coatLo, 3); bar(q, [x + (u - x) * 0.85, y + (v - y) * 0.85], [u, v], 4, silver, 3) })
    if (side) {
      const x = 50, hx = x + 7, hy = 25 + d
      sleeve([[x + 2, 39 + d], [x - 12, 38 + d], [x - 19, 28 + d + s]]); sword(x - 20, 26 + d + s, x - 26 - w, 2); fist(x - 20, 26 + d + s)
      boot([x - 2, 58 + d], [x + 4 - s * 3, 72], [x - 13 - s * 3, 73], -2); sheath(x + 1, 50 + d, x - 31, 65 + d + w);
      L(q => { q.poly([[x - 12, 62 + d], [x - 10, 44 + d], [x - 3, 35 + d], [x + 8, 35 + d], [x + 12, 44 + d], [x + 8, 60 + d], [x - 2, 66 + d]], studs(x, 49 + d, 13, 15)); q.poly([[x - 12, 56 + d], [x + 9, 54 + d], [x + 8, 58 + d], [x - 12, 60 + d]], hideLo); q.ellipse(x - 2, 57 + d, 3.5, 3.5, round(x - 2, 57 + d, 4, 4, brass, gold, goldLo)) })
      boot([x - 1, 61 + d], [x + 15 + s * 2, 56 + d], [x + 13 + s * 4, 73 - (s > 0 ? 2 : 0)], 5)
      L(q => { rope(q, [[hx - 7, hy], [hx - 12, hy + 9], [hx - 9, hy + 17], [hx - 14 - w, hy + 23]], 6, 2, hair); rope(q, [[hx - 5, hy], [hx - 7, hy + 10], [hx - 5, hy + 18], [hx - 7 - w, hy + 24]], 6, 2, hair); q.line(hx - 10, hy + 7, hx - 9, hy + 15, sheen) })
      L(q => { q.ellipse(hx, hy + 1, 9, 9.5, round(hx, hy + 2, 11, 12, skin, skin, shade)); q.poly([[hx + 6, hy], [hx + 11, hy + 4], [hx + 7, hy + 6]], skin); q.rect(hx + 4, hy, 4, 4, WHITE); q.rect(hx + 6, hy, 2, 4, INK); q.rect(hx + 3, hy - 2, 5, 1, hair); q.rect(hx + 5, hy + 7, 4, 1, hex('#a04a48')); q.ellipse(hx - 4, hy + 1, 5.5, 8, hair); q.line(hx - 1, hy - 4, hx, hy + 7, hair, 2) })
      L(q => tricorn(q, 'side', hx, hy - 4, goldHi, gold, goldLo, brass, 0.95))
      L(q => q.poly([[x - 4, 36 + d], [x + 6, 34 + d], [x + 12, 38 + d], [x + 5, 41 + d], [x - 5, 41 + d]], round(x + 2, 37 + d, 9, 5, coatHi, coatLo, INK)))
      const h: Pt = [x + 25 + s, 60 + d]; sword(h[0], h[1], x + 62, 44 + d + w); sleeve([[x + 2, 43 + d], [x + 11, 52 + d], [h[0] - 2, h[1] - 1]]); fist(h[0], h[1]); guard(x + 2, 42 + d, 1); return
    }
    const hx = cx + 1, hy = 26 + d, low: Pt = [cx + 25, 60 + d + s], high: Pt = [cx - 25, 27 + d - s]
    const reach = () => { sword(low[0], low[1], cx + 54, 42 + d + s + w); sleeve([[cx + 11, 42 + d], [cx + 19, 52 + d], [low[0] - 2, low[1] - 1]]); fist(low[0], low[1]); guard(cx + 13, 41 + d, 1) }
    const raised = () => { sword(high[0], high[1], cx - 33 - w, 2); sleeve([[cx - 11, 42 + d], [cx - 21, 40 + d], [high[0], high[1] + 2]]); fist(high[0], high[1]) }
    if (back) { reach(); raised() } else sheath(cx - 6, 50 + d, cx - 32, 66 + d + w)
    boot([cx - 5, 61 + d], [cx - 13, 69 - (s > 0 ? 1 : 0)], [cx - 18 - s, 74 - 1], -2)
    if (back) boot([cx + 5, 61 + d], [cx + 14, 57 + d], [cx + 13, 73 - (s < 0 ? 2 : 0)], 3)
    L(q => { q.poly([[cx - 13, 38 + d], [cx + 13, 38 + d], [cx + 10, 54 + d], [cx + 13, 66 + d], [cx + 2, 63 + d], [cx - 2, 67 + d], [cx - 13, 65 + d], [cx - 10, 54 + d]], studs(cx, 51 + d, 14, 15)); q.rect(cx - 11, 54 + d, 22, 4, hideLo); if (!back) { q.ellipse(cx, 56 + d, 3.6, 3.6, round(cx, 56 + d, 4, 4, brass, gold, goldLo)); q.line(cx - 9, 41 + d, cx + 6, 53 + d, hide, 3) } })
    if (back) sheath(cx + 8, 47 + d, cx - 26, 64 + d + w)
    else boot([cx + 4, 62 + d], [cx + 14, 57 + d], [cx + 13, 73 - (s < 0 ? 2 : 0)], 3)
    L(q => q.poly([[cx - 11, 37 + d], [cx, 34 + d], [cx + 11, 37 + d], [cx + 7, 43 + d], [cx - 7, 43 + d]], round(cx, 39 + d, 11, 5, coatHi, coatLo, INK)))
    if (!back) { raised(); reach() } else guard(cx + 13, 41 + d, 1)
    if (back) { L(q => { q.ellipse(hx, hy + 1, 10, 10, hair); for (const u of [-7, -3, 1, 5]) rope(q, [[hx + u * 0.9, hy], [hx + u * 1.1, hy + 10], [hx + u * 0.9 + w * 0.5, hy + 21 + (u + 9) % 4]], 5.5, 2, u === -3 ? sheen : hair) }); L(q => tricorn(q, 'back', hx, hy - 4, goldHi, gold, goldLo, brass, 0.9)); return }
    L(q => { q.ellipse(hx, hy + 1, 9, 10, round(hx - 1, hy + 1, 11, 13, lit(skin, 1.1), skin, shade)); for (const u of [-1, 1]) { q.rect(hx + u * 4 - 2, hy + 1, 4, 4, WHITE); q.rect(hx + u * 4 - 1 + (u < 0 ? 1 : 0), hy + 1, 2, 4, hex('#3a2a50')); q.line(hx + u * 2 - 0.5, hy, hx + u * 6 - 0.5, hy - 1, hair) } q.rect(hx - 1, hy + 5, 2, 2, shade); q.rect(hx - 2, hy + 8, 5, 1, hex('#a04a48')) })
    L(q => { rope(q, [[hx - 8, hy - 3], [hx - 10, hy + 7], [hx - 8, hy + 14], [hx - 11 + w, hy + 20]], 5, 2, hair); q.line(hx - 9, hy + 3, hx - 9, hy + 10, sheen) }); L(q => { rope(q, [[hx + 8, hy - 3], [hx + 9, hy + 8], [hx + 12, hy + 15], [hx + 9 + w, hy + 24]], 6.5, 2, hair); rope(q, [[hx + 8, hy], [hx + 8, hy + 10], [hx + 6 + w, hy + 20]], 4, 2, hair); q.line(hx + 9, hy + 4, hx + 10, hy + 12, sheen) })
    L(q => tricorn(q, 'front', hx, hy - 4, goldHi, gold, goldLo, brass, 0.9))
  } },

  /** A frog as big as a barn, olive and gold with rust-red blotches and moss down its back, a crest over each round grey eye and a mouth that goes on and on, full of crooked teeth; somebody's arm still hangs out at the corner, and waves. */
  theGitrogMonster: { w: 128, h: 96, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 64, foot = 94, s = legs(step), d = sink(step) * 2, w = [0, 1.5, 0, -1.5][step % 4]
    const hide = hex('#8f8836'), hi = hex('#cdbb52'), lo = hex('#55542a'), moss = hex('#4a5630'), mossHi = hex('#77824a'), mossLo = hex('#2c3524'), rust = hex('#c9602c'), rustHi = hex('#f09242'), belly = hex('#bfae62'), eye = hex('#8fb0b6'), eyeLo = hex('#4f6c78'), tooth = hex('#f5ecc8'), gum = hex('#40201e')
    const L = (draw: (q: Pixels) => void) => before(p, draw, back)
    // Blotches and warts that sit still on the skin: `at` is where the skin is, so that they go along when it moves.
    const skin = (x: number, y: number, rx: number, ry: number, a = hi, b = hide, c = lo): Fill => { const f = round(x, y, rx, ry, a, b, c); return (u, v) => { const i = Math.round(u - x) + 300, j = Math.round(v - y) + 300, n = Math.sin(i * 0.23 + 1) + Math.sin(j * 0.31 + i * 0.11) + Math.sin((i - j) * 0.17); return n > 2.05 ? rust : (i * 7 + j * 13) % 41 === 0 ? a : (i * 5 + j * 11) % 47 === 0 ? c : f(u, v) } }
    const mossy = (x: number, y: number, rx: number, ry: number): Fill => { const f = round(x, y, rx, ry, mossHi, moss, mossLo); return (u, v) => { const i = Math.round(u - x) + 300, j = Math.round(v - y) + 300; return Math.abs(Math.sin(i * 0.3 + Math.sin(j * 0.4) * 1.4)) < 0.1 && j % 7 < 4 ? belly : (i * 7 + j * 13) % 43 < 2 ? mossHi : f(u, v) } }
    const foot4 = (q: Pixels, x: number, y: number, dir: number, t: number, wide = 9) => { for (const u of side ? [0, 5, 10] : [-wide, -wide / 3, wide / 3, wide]) { const m = side ? x + dir * u : x + u; limb(q, [[x, y - 4], [m + (side ? 3 : 0), y - 2]], 5, lit(hide, t), 4.6); q.rect(m + (side ? 4 : 0) - 1, y - 2, 3, 2, lit(hi, t)) } }
    const eyeball = (q: Pixels, x: number, y: number, r: number, look: number) => { q.ellipse(x, y, r + 3, r + 2.5, skin(x, y, r + 3, r + 3)); q.ellipse(x + look, y + 0.5, r, r, INK); q.ellipse(x + look, y + 0.5, r - 1, r - 1, round(x, y, r, r, lit(eye, 1.3), eye, eyeLo)); q.ellipse(x + look * 1.6, y + 0.5, r * 0.5, r * 0.55, INK); q.rect(x + look * 1.6 - 2, y - r * 0.45, 2, 2, WHITE); q.poly([[x - r - 2, y - r * 0.3], [x - r * 0.6, y - r], [x + r * 0.6, y - r], [x + r + 2, y - r * 0.3], [x + r * 0.5, y - r - 3], [x - r * 0.5, y - r - 3]], hide) }
    const crest = (q: Pixels, pts: Pt[]) => { for (const [i, [x, y]] of pts.entries()) { q.ellipse(x, y, 3.6, 3, rust); q.rect(x - 2, y - 3 + (i % 2), 3, 1, rustHi) } }
    // The arm, in what is left of a good shirt.
    const guest = (x: number, y: number) => L(q => { const v = w * 1.6; limb(q, [[x, y - 2], [x + 1, y + 7], [x + 1 + v * 0.5, y + 13]], 6.5, round(x, y + 5, 6, 10, WHITE, hex('#e4dccb'), hex('#aaa094')), 6); bar(q, [x - 2 + v * 0.5, y + 13], [x + 4 + v * 0.5, y + 13], 2, hex('#a2433c'), 2); q.rect(x - 2 + v * 0.5, y + 12, 7, 3, hex('#a2433c')); limb(q, [[x + 1 + v * 0.5, y + 16], [x + 1 + v, y + 20]], 5, hex('#eab793'), 5); for (const u of [-2, 0, 2]) q.line(x + 1 + v + u - 0.5, y + 21, x + 1 + v * 1.4 + u * 1.5 - 0.5, y + 25 - Math.abs(u) * 0.5, u ? hex('#eab793') : hex('#c98d6e'), u === 0 ? 1 : 2); q.line(x + 3 + v, y + 19, x + 6 + v, y + 21, hex('#eab793'), 2) })
    const teeth = (q: Pixels, at: Pt[], down: boolean, seed: number) => { const c = curve(at, 20); let far = 0, i = seed; for (let k = 1; k < c.length; k++) { far += Math.hypot(c[k][0] - c[k - 1][0], c[k][1] - c[k - 1][1]); if (far < 4.4) continue; far = 0; i++; const l = 3.5 + ((i * 7) % 4), [x, y] = c[k]; q.poly([[x - 1.8, y], [x + 1.8, y], [x + ((i % 3) - 1) * 0.8, y + (down ? l : -l)]], tooth) } }
    if (side) {
      const x = 46, y = 50 + d, hx = 88, hy = 42 + d
      L(q => { limb(q, [[x + 30, 62 + d], [x + 42 - s * 3, 78], [x + 40 - s * 6, 89]], 15, lit(hide, 0.62), 9); foot4(q, x + 40 - s * 6, foot - (s < 0 ? 3 : 0), 1, 0.66) }); L(q => { limb(q, [[x - 14, 70], [x - 4 + s * 3, 80], [x - 12 + s * 5, 89]], 14, lit(hide, 0.6), 8); foot4(q, x - 10 + s * 5, foot - (s > 0 ? 3 : 0), 1, 0.66) })
      L(q => { q.poly([[x - 36, y + 20], [x - 39, y + 4], [x - 30, y - 18], [x - 10, y - 33], [x + 14, y - 38], [x + 40, y - 32], [x + 52, y], [x + 40, y + 24], [x + 10, y + 34], [x - 20, y + 32]], (u, v) => { const t = (v - (y + 8)) + Math.sin(u * 0.3) * 3, f = t > 0 ? skin(x + 5, y + 8, 46, 38, belly) : mossy(x, y, 44, 36); return typeof f === 'function' ? f(u, v) : f }); for (let i = 0; i < 7; i++) { const [u, v] = ([[-35, -6], [-29, -18], [-20, -26], [-9, -32], [3, -36], [15, -38], [26, -36]] as Pt[])[i]; q.ellipse(x + u, y + v + 1, 3.4, 2.6, i % 2 ? moss : mossHi) } })
      // The haunch, folded.
      L(q => { limb(q, [[x - 17 + s * 2, 89], [x - 28 - s, 78]], 9, lit(hide, 0.85), 11); foot4(q, x - 18 - s * 5 + s * 2, foot - (s < 0 ? 3 : 0), 1, 0.95); q.ellipse(x - 17, 70 + d * 0.5, 20, 15, skin(x - 17, 70, 21, 16)); q.line(x - 32, 78 + d * 0.5, x - 4, 79 + d * 0.5, lo, 2) })
      L(q => { q.poly([[hx - 20, hy + 18], [hx + 24, hy + 14], [hx + 28, hy + 20], [hx + 22, hy + 30], [hx + 6, hy + 35], [hx - 14, hy + 32], [hx - 25, hy + 24]], skin(hx + 2, hy + 22, 28, 14, belly)); q.line(hx - 14, hy + 27, hx + 4, hy + 31, lo); q.line(hx + 8, hy + 30, hx + 20, hy + 26, lo) })
      L(q => {
        q.poly([[hx - 27, hy + 18], [hx - 26, hy - 8], [hx - 14, hy - 24], [hx + 6, hy - 25], [hx + 14, hy - 15], [hx + 29, hy - 8], [hx + 35, hy + 3], [hx + 33, hy + 16], [hx + 14, hy + 15], [hx - 6, hy + 21], [hx - 18, hy + 24]], skin(hx + 2, hy - 2, 32, 24)); crest(q, [[hx + 29, hy - 7], [hx + 24, hy - 11], [hx + 18, hy - 13]])
        q.ellipse(hx + 29, hy + 1, 2.4, 1.8, INK); q.poly([[hx - 20, hy + 18], [hx - 6, hy + 17], [hx + 14, hy + 11], [hx + 33, hy + 12], [hx + 31, hy + 19], [hx + 14, hy + 20], [hx - 6, hy + 23]], gum); teeth(q, [[hx - 14, hy + 17], [hx - 4, hy + 16.5], [hx + 14, hy + 11.5], [hx + 32, hy + 12]], true, 1); teeth(q, [[hx - 2, hy + 24], [hx + 14, hy + 21], [hx + 29, hy + 20]], false, 2); q.line(hx - 24, hy + 20, hx - 18, hy + 17, lo, 2)
      }); L(q => { eyeball(q, hx + 1, hy - 12, 9, 1); crest(q, [[hx - 11, hy - 20], [hx - 5, hy - 24], [hx + 2, hy - 25], [hx + 8, hy - 23]]) })
      guest(hx + 7, hy + 18); L(q => { limb(q, [[x + 20, 62 + d], [x + 30 + s * 3, 77], [x + 22 + s * 6, 88]], 18, skin(x + 24, 70, 15, 18), 10); foot4(q, x + 22 + s * 6, foot - (s > 0 ? 3 : 0), 1, 1) }); return
    }
    const fore = (u: number) => L(q => { const up = s * u > 0 ? 3 : 0; limb(q, [[cx + u * 22, 66 + d], [cx + u * 32, 77 - up], [cx + u * 27, 88 - up]], 17, skin(cx + u * 28, 74, 13, 17, u < 0 ? hi : hide), 10); foot4(q, cx + u * 28, foot - up, 1, u < 0 ? 1 : 0.88, 8) })
    const haunch = (u: number) => L(q => { const up = s * u < 0 ? 2 : 0; q.ellipse(cx + u * 41, 72 + d * 0.5, 16, 17, skin(cx + u * 41, 72, 16, 17, back ? hi : hide, back ? hide : lo, lo)); foot4(q, cx + u * 46, foot - up, 1, back ? 0.95 : 0.75, 8) })
    if (back) { fore(-1); fore(1); L(q => { q.ellipse(cx, 36 + d, 33, 22, skin(cx, 36 + d, 33, 22)) }); L(q => { for (const u of [-1, 1]) { q.ellipse(cx + u * 22, 21 + d, 12, 11, skin(cx + u * 22, 21 + d, 12, 11)); crest(q, [[cx + u * 14, 12 + d], [cx + u * 20, 10 + d], [cx + u * 27, 12 + d]]) } }) } else for (const u of [-1, 1]) haunch(u)
    L(q => { q.ellipse(cx, 52 + d, 44, back ? 36 : 40, mossy(cx, 50 + d, 44, 38)); for (let i = 0; i < 9; i++) { const a = Math.PI * (1.12 + i * 0.095); q.ellipse(cx + Math.cos(a) * 42, 52 + d + Math.sin(a) * (back ? 35 : 39), 3.6, 3, i % 2 ? mossHi : moss) } if (back) for (let i = 0; i < 6; i++) { q.ellipse(cx, 24 + d + i * 10, 5 - i * 0.4, 3.4, round(cx, 24 + d + i * 10, 5, 4, belly, mossHi, mossLo)) } })
    if (back) { for (const u of [-1, 1]) haunch(u); return }
    L(q => { q.ellipse(cx, 76 + d * 0.5, 28, 14, skin(cx, 74, 30, 16, belly, belly, hide)) }); fore(-1); fore(1)
    const hy = 46 + d
    L(q => { q.poly([[cx - 36, hy + 8], [cx + 36, hy + 8], [cx + 33, hy + 21], [cx + 20, hy + 30], [cx - 20, hy + 30], [cx - 33, hy + 21]], skin(cx, hy + 18, 37, 14, belly)); q.line(cx - 20, hy + 27, cx + 18, hy + 27, lo); q.line(cx - 28, hy + 23, cx - 14, hy + 25, lo) })
    L(q => {
      q.poly([[cx - 38, hy + 12], [cx - 37, hy - 8], [cx - 26, hy - 22], [cx, hy - 20], [cx + 26, hy - 22], [cx + 37, hy - 8], [cx + 38, hy + 12], [cx + 26, hy + 17], [cx, hy + 11], [cx - 26, hy + 17]], skin(cx, hy - 4, 38, 20))
      q.poly([[cx - 36, hy + 12], [cx - 22, hy + 9], [cx, hy + 5], [cx + 22, hy + 9], [cx + 36, hy + 12], [cx + 27, hy + 20], [cx, hy + 19], [cx - 27, hy + 20]], gum); teeth(q, [[cx - 34, hy + 12], [cx - 20, hy + 8.5], [cx, hy + 5], [cx + 20, hy + 8.5], [cx + 34, hy + 12]], true, 1); teeth(q, [[cx - 28, hy + 20], [cx, hy + 19.5], [cx + 28, hy + 20]], false, 3)
      q.ellipse(cx + 8, hy - 4, 7, 5, hide); for (const u of [-1, 1]) q.ellipse(cx + u * 6, hy - 4, 2.6, 1.8, INK); crest(q, [[cx - 7, hy - 15], [cx, hy - 17], [cx + 7, hy - 15]])
    })
    L(q => { for (const u of [-1, 1]) { eyeball(q, cx + u * 24, hy - 18, 9.5, u * -0.8); crest(q, [[cx + u * 16, hy - 28], [cx + u * 22, hy - 31], [cx + u * 29, hy - 29]]) } })
    guest(cx + 27, hy + 17)
  } },

  /** A cathar with a case: black tricorn with a silver edge over a cap and straw-colored hair, a fan of dark steel at the throat, a mustard tunic with silver buttons, white shoulder plates with a golden heron, a sword on the back; in one hand, on a clean white cloth, a fistful of something that should not wriggle, and a face that says so. */
  thrabenInspector: { w: 100, h: 92, body: 45, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 50, foot = 90, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], a = (step * Math.PI) / 2
    const felt = hex('#33333e'), feltHi = hex('#5e6070'), feltLo = hex('#1b1a24'), silver = hex('#c6cbd8'), dull = hex('#767c8e'), skin = hex('#f0c5a2'), shade = hex('#bf8468'), straw = hex('#e8cd6c'), strawLo = hex('#b18f3c'), mustard = hex('#c9a432'), mustardHi = hex('#ecd065'), mustardLo = hex('#856720'), sleeve = hex('#8da0ba'), sleeveHi = hex('#c2d0e2'), sleeveLo = hex('#566480'), white = hex('#f4f2ea'), gold = hex('#d3a83c'), olive = hex('#7c7248'), oliveLo = hex('#4d472e'), oliveHi = hex('#a09564'), strap = hex('#3b2e2c'), glove = hex('#d98a2c'), worm = hex('#95687c'), wormHi = hex('#cf9fa8'), wormLo = hex('#5f3c54')
    const L = (draw: (q: Pixels) => void) => before(p, draw, back)
    const tunic = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, mustardHi, mustard, mustardLo), arm = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, sleeveHi, sleeve, sleeveLo)
    const boot = (x: number, lift: number, toe: number, t: number) => L(q => { q.rect(x - 5, 66, 9, 20 - lift, lit(hex('#5a4438'), t)); q.rect(x - 5, 74 - lift, 9, 2, lit(hex('#8a6a4c'), t)); q.rect(x - 5 + Math.min(0, toe), foot - 5 - lift, 9 + Math.abs(toe), 5, lit(strap, t * 1.2)) })
    const cloak = (l: number, r: number, top: number) => L(q => q.poly([[l + 8, top], [r - 8, top], [r, top + 20], [r + 2 + w, 79], [(l + r) / 2 + w, 81], [l - 2 + w, 79], [l, top + 20]], (u, v) => { const k = Math.sin((u - w * (v - top) * 0.03) * 0.6); return k > 0.6 ? oliveHi : k < -0.5 ? oliveLo : olive }))
    // White, edged in black and silver, and the golden bird of the cathars on it, one leg up.
    const plate = (x: number, y: number, dir: number) => L(q => {
      const S = (k: number): Pt[] => ([[-8, -7], [0, -10], [8, -8], [10, 2], [9, 11], [0, 9], [-8, 11], [-9, 2]] as Pt[]).map(([u, v]): Pt => [x + dir * u * k * 0.84, y + v * k * 0.92])
      q.poly(S(1.12), silver); q.poly(S(1), felt); q.poly(S(0.76), (u) => ((u - x) * dir > 4 ? hex('#cfd4de') : white))
      const g = (u: number, v: number, m: number, n: number, k = 1) => q.line(x + dir * u, y + v, x + dir * m, y + n, gold, k); q.ellipse(x, y + 1, 3.6, 2.4, gold); g(2, 0, 3, -5, 2); g(3, -5, 7, -4); g(-3, 0, -6, -3); g(0, 3, 0, 6); g(2, 3, 4, 5)
    })
    const hilt = (x: number, y: number, u: number, v: number) => L(q => { bar(q, [x, y], [u, v], 3.4, strap); for (const t of [0.25, 0.5, 0.75]) { const m: Pt = [x + (u - x) * t, y + (v - y) * t]; bar(q, [m[0] - 2, m[1]], [m[0] + 2, m[1]], 1.4, dull) } q.ellipse(u, v, 3.4, 3.4, round(u, v, 4, 4, silver, dull, felt)); bar(q, [x - 5, y + 2], [x + 5, y - 4], 2.6, silver) })
    const find = (x: number, y: number) => {
      L(q => { for (const [i, [u, v]] of ([[-13, -8], [-7, -15], [1, -17], [9, -14], [14, -7], [15, 1]] as Pt[]).entries()) { const k = Math.sin(a + i * 1.7) * 2.4; rope(q, [[x, y - 2], [x + u * 0.45 + k, y + v * 0.5 - 1], [x + u * 0.8 - k, y + v * 0.9], [x + u + k, y + v + (i % 2 ? 2 : -1)]], 3.4, 1.4, i % 3 === 0 ? wormHi : i % 3 === 1 ? worm : wormLo) } })
      L(q => { q.poly([[x - 7, y + 1], [x + 8, y], [x + 12, y + 9 + w * 0.5], [x + 7, y + 20 - w], [x + 2, y + 13], [x - 4, y + 21 + w], [x - 11, y + 12]], (u, v) => (Math.sin((u - x) * 0.7 + (v - y) * 0.15) < -0.6 ? hex('#b9c4da') : white)) })
      L(q => { q.ellipse(x, y, 5.5, 4.6, round(x, y, 6, 5, lit(glove, 1.35), glove, lit(glove, 0.65))); for (const u of [-3, 0, 3]) q.line(x + u, y - 4, x + u, y, lit(glove, 0.6)) })
      L(q => { const k = Math.sin(a) * 2; rope(q, [[x - 2, y - 4], [x - 7, y - 1], [x - 6 + k, y + 8], [x - 9 + k, y + 15]], 3, 1.3, worm); rope(q, [[x + 1, y - 4], [x + 7, y - 2], [x + 9 - k, y + 5]], 3, 1.3, wormHi) })
    }
    const skirt = (x: number, top: number, low: number) => L(q => { q.poly([[x - top, 56 + d], [x + top, 56 + d], [x + low + w * 0.5, 74 + d], [x - low + w * 0.5, 74 + d]], (u, v) => { const k = Math.sin((u - x) * 0.5); return v > 71 + d ? white : k > 0.75 ? mustardHi : k < -0.7 ? mustardLo : mustard }); if (!back && !side) q.rect(x - 1, 60 + d, 1, 15, mustardLo) })
    const collar = (x: number, half: number) => L(q => { q.poly([[x - half, 36 + d], [x - 3, 38 + d], [x + 3, 38 + d], [x + half, 36 + d], [x + half + 4, 42 + d], [x, 51 + d], [x - half - 4, 42 + d]], silver); q.poly([[x - half + 1, 39 + d], [x - 3, 41 + d], [x + 3, 41 + d], [x + half - 1, 39 + d], [x + half + 1, 42 + d], [x, 48 + d], [x - half - 1, 42 + d]], (u) => (Math.abs(Math.round(u - x)) % 3 === 0 ? feltLo : felt)); if (!side) q.rect(x - 1, 41 + d, 2, 6, dull) })
    if (side) {
      const x = 42, hx = x + 4, hy = 22 + d
      hilt(x - 9, 38 + d, x - 18, 19 + d); boot(x + 1 - s * 7, s < 0 ? 2 : 0, 4, 0.72)
      cloak(x - 20, x + 4, 36 + d); boot(x + s * 7, s > 0 ? 2 : 0, 4, 1); skirt(x, 9, 13)
      L(q => { q.poly([[x - 9, 36 + d], [x + 8, 36 + d], [x + 11, 46 + d], [x + 9, 58 + d], [x - 9, 58 + d]], tunic(x, 46 + d, 12, 14)); q.rect(x - 10, 55 + d, 20, 4, strap); q.rect(x + 5, 54 + d, 5, 6, silver); q.rect(x + 7, 56 + d, 2, 2, strap); for (const v of [44, 48, 52]) q.rect(x + 8, v + d, 2, 2, silver) })
      L(q => { q.ellipse(hx - 1, hy + 1, 9.5, 10.5, round(hx + 1, hy + 2, 13, 21, lit(skin, 1.1), skin, shade)); q.poly([[hx + 6, hy], [hx + 11, hy + 5], [hx + 7, hy + 6]], skin); q.rect(hx + 3, hy + 1, 4, 3, WHITE); q.rect(hx + 5, hy + 1, 2, 3, hex('#4a5a78')); q.line(hx + 2, hy - 2, hx + 7, hy, strawLo); q.line(hx + 4, hy + 9, hx + 8, hy + 8, hex('#8a4440')) })
      L(q => { q.poly([[hx - 10, hy - 5], [hx + 1, hy - 5], [hx, hy + 5], [hx - 3, hy + 12], [hx - 10, hy + 11]], round(hx - 5, hy + 2, 7, 9, silver, dull, felt)); q.rect(hx - 1, hy - 3, 2, 9, straw); rope(q, [[hx - 5, hy + 10], [hx - 4, hy + 13], [hx - 7 - w * 0.5, hy + 17]], 5, 2.5, straw) })
      L(q => tricorn(q, 'side', hx, hy - 4, feltHi, felt, feltLo, silver)); collar(x + 3, 7)
      const h: Pt = [x + 32, 43 + d + s * 0.6]; L(q => limb(q, [[x + 1, 46 + d], [x + 12, 56 + d], [h[0] - 5, h[1] + 4]], 9, arm(x + 12, 52 + d, 14, 9), 7)); find(h[0], h[1]); plate(x - 1, 44 + d, 1); return
    }
    L(q => q.rect(cx - 5, 30 + d, 10, 9, shade)); const hx = cx, hy = 22 + d, h: Pt = [cx + 32, 43 + d - s * 0.6]
    const holding = () => { L(q => limb(q, [[cx + 14, 46 + d], [cx + 23, 58 + d], [h[0] - 3, h[1] + 5]], 9.5, arm(cx + 20, 52 + d, 10, 10), 7.5)); find(h[0], h[1]) }
    const hanging = () => { L(q => { limb(q, [[cx - 15, 46 + d], [cx - 20, 56 + d], [cx - 19, 64 + d + s]], 9.5, arm(cx - 18, 52 + d, 7, 12), 8); q.ellipse(cx - 19, 71 + d + s, 4, 4, glove); q.rect(cx - 21, 72 + d + s, 4, 1, lit(glove, 0.6)) }); L(q => { q.poly([[cx - 25, 56 + d + s], [cx - 14, 56 + d + s], [cx - 15, 68 + d + s], [cx - 23, 68 + d + s]], u => ((u - cx + 50) % 4 < 1 ? gold : white)); q.rect(cx - 25, 56 + d + s, 11, 2, silver) }) }
    if (!back) { hilt(cx - 13, 37 + d, cx - 23, 17 + d); cloak(cx - 17, cx + 19, 37 + d) } else { holding(); hanging() }
    boot(cx - 6, s > 0 ? 3 : 0, -2, 1); boot(cx + 7, s < 0 ? 3 : 0, 2, 0.82); skirt(cx, 11, 16)
    L(q => {
      q.poly([[cx - 14, 37 + d], [cx + 14, 37 + d], [cx + 11, 58 + d], [cx - 11, 58 + d]], tunic(cx, 47 + d, 14, 14)); if (!back) { for (const v of [44, 48, 52]) { q.rect(cx - 9, v + d, 2, 2, white); q.rect(cx + 7, v + d, 2, 2, white) } bar(q, [cx - 9, 43 + d], [cx + 11, 58 + d], 5, strap); q.poly([[cx - 1, 46 + d], [cx + 5, 49 + d], [cx + 1, 54 + d]], gold) }
      q.rect(cx - 12, 56 + d, 24, 4, strap); if (!back) { q.rect(cx - 6, 54 + d, 8, 7, silver); q.rect(cx - 4, 56 + d, 4, 3, strap) }
    })
    if (back) { cloak(cx - 18, cx + 18, 37 + d); L(q => bar(q, [cx - 12, 40 + d], [cx + 11, 74 + d], 6, strap, 4)); hilt(cx - 13, 38 + d, cx - 23, 18 + d) } else { hanging(); holding() }
    plate(cx - 19, 44 + d, -1); plate(cx + 19, 44 + d, 1); if (!back) collar(cx, 7)
    if (back) L(q => { q.ellipse(hx, hy + 2, 10, 11, round(hx, hy + 1, 11, 12, silver, dull, felt)); for (const u of [-5, 0, 5]) rope(q, [[hx + u, hy + 9], [hx + u * 1.1, hy + 13], [hx + u + w * 0.5, hy + 17]], 5.5, 2.5, u ? straw : strawLo) })
    else {
      L(q => { q.ellipse(hx, hy + 1, 9, 10.5, round(hx - 1, hy + 2, 12, 19, lit(skin, 1.1), skin, shade)); for (const u of [-1, 1]) { q.rect(hx + u * 4 - 2, hy + 1, 4, 3, WHITE); q.rect(hx + u * 4, hy + 1, 2, 3, hex('#4a5a78')) } q.line(hx - 6, hy - 2, hx - 2, hy, strawLo); q.line(hx + 2, hy - 2, hx + 6, hy - 3, strawLo); q.rect(hx, hy + 4, 2, 3, shade); q.line(hx - 2, hy + 9, hx + 2, hy + 8, hex('#8a4440')); q.set(hx + 3, hy + 9, hex('#8a4440')) })
      L(q => { for (const u of [-1, 1]) { q.poly([[hx + u * 7, hy - 5], [hx + u * 12, hy - 5], [hx + u * 12, hy + 7], [hx + u * 8, hy + 12]], u < 0 ? silver : dull); q.line(hx + u * 7.5 - 0.5, hy - 3, hx + u * 8 - 0.5, hy + 8, straw, 2); rope(q, [[hx + u * 9, hy + 8], [hx + u * 10, hy + 14], [hx + u * 8 + w * 0.5, hy + 21]], 4.6, 2, u < 0 ? straw : strawLo) } })
    }
    L(q => tricorn(q, back ? 'back' : 'front', hx, hy - 4, feltHi, felt, feltLo, silver))
  } },
} satisfies Record<string, Beast>
