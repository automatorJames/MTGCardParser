import { type Fill, hex, lit, type Pixels, type RGB } from '../pixels.ts'
import { type Beast, type BeastView, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Spot = [number, number]
/** A number from 0 to 1 that is always the same for the same place. */
const grain = (x: number, y: number) => { const v = Math.sin(x * 12.9898 + y * 78.233) * 43758.5453; return v - Math.floor(v) }
/** A point on a smooth curve through the given ones. */
const along = (pts: Spot[], t: number): Spot => {
  const n = pts.length - 1, i = Math.min(n - 1, Math.floor(t * n)), f = t * n - i, at = (k: number) => pts[Math.max(0, Math.min(n, k))], [a, b, c, d] = [at(i - 1), at(i), at(i + 1), at(i + 2)]
  const one = (k: 0 | 1) => 0.5 * (2 * b[k] + (c[k] - a[k]) * f + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * f * f + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * f * f * f)
  return [one(0), one(1)]
}
/** A curve as thick as `wide` says at each place along it. */
const curve = (p: Pixels, pts: Spot[], wide: (t: number) => number, f: (t: number) => Fill) => {
  for (let i = 0; i <= 60; i++) { const t = i / 60, [x, y] = along(pts, t), r = wide(t); if (r < 1) p.rect(Math.floor(x), Math.floor(y), 1, 1, f(t)); else p.ellipse(x, y, r, r, f(t)) }
}
/** Long wool hanging in locks from a line down to about `y1`. */
const fringe = (p: Pixels, x0: number, x1: number, y0: (x: number) => number, y1: number, f: RGB, sway: number) => {
  const hi = lit(f, 1.22), lo = lit(f, 0.7)
  for (let x = Math.round(x0); x < x1; x++) { const lock = Math.floor(x / 3), end = y1 - (x % 3 === 1 ? 0 : 2) - Math.round(grain(lock, 3) * 3) + (lock % 2 ? sway : 0); for (let y = Math.round(y0(x)); y <= end; y++) p.set(x, y, x % 3 === 2 ? lo : x % 3 === 0 && grain(lock, Math.floor(y / 4)) > 0.62 ? hi : f) }
}

/** Ice Age. */
export const ICE_AGE = {
  /** A wisp of grey with a lamp for a head, thin hands hanging, and wings like long leaves flecked with blue. Now and then it isn't quite there. */
  blinkingSpirit: { w: 60, h: 52, body: 31, flies: true, glow: 0.3, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = step % 4, up = [0, 0.24, 0.05, -0.24][t], cx = side ? 35 : 30, pale = hex('#dfe5e6'), grey = hex('#a9b4ba'), dim = hex('#76838e'), blue = hex('#4a8fd8')
    const leaf = (pts: Spot[], wide: number, f: RGB) => curve(p, pts, u => wide * Math.sin(Math.min(1, u * 0.93 + 0.07) * Math.PI) ** 0.8, () => (x, y) => (grain(Math.floor(x / 2), Math.floor(y / 2)) > 0.84 ? blue : f))
    // A wing goes out from the shoulder at an angle, and bends at the end.
    const wing = (x: number, y: number, dir: number, a: number, len: number, droop: number, wide: number, f: RGB) => { const u = Math.cos(a) * dir * len, v = -Math.sin(a) * len; leaf([[x, y], [x + u * 0.35, y + v * 0.5 - 1], [x + u * 0.7, y + v * 0.95], [x + u, y + v + droop]], wide, f) }
    const y = 29
    if (side) {
      wing(cx - 4, y, -1, 0.9 + up, 28, 1, 3.4, grey); wing(cx - 5, y + 2, -1, 0.12 + up, 25, 0, 3.6, lit(grey, 0.92))
      curve(p, [[cx - 9, y + 3], [cx - 16, y + 9 - t % 2], [cx - 23, y + 14], [cx - 28, y + 20 - (t % 2)]], u => 2.6 * (1 - u) + 0.4, () => grey)
      curve(p, [[cx + 5, y - 2], [cx - 2, y + 1], [cx - 9, y + 3]], () => 3, u => (Math.round(u * 60) % 9 < 3 ? dim : grey))
      const hand = legs(step)
      p.line(cx + 2, y, cx - 1 + hand, y + 8, dim, 2); p.line(cx - 1 + hand, y + 8, cx + 4 + hand, y + 14, dim, 1)
      p.line(cx + 4, y, cx + 3 - hand, y + 9, pale, 2); p.line(cx + 3 - hand, y + 9, cx + 7 - hand, y + 15, pale, 1); p.line(cx + 3 - hand, y + 9, cx + 4 - hand, y + 17, pale, 1)
      // The near one arches up and forward over its head.
      leaf([[cx - 1, y - 1], [cx - 4, y - 10], [cx + 2, y - 18 - up * 8], [cx + 12, y - 19 - up * 8], [cx + 18, y - 12 - up * 14]], 3.4, pale)
    } else {
      const wings = () => { for (const d of [-1, 1]) { wing(cx + d * 2, y + 3, d, -0.1 + up * 0.8, 22, 4, 3.4, d < 0 ? grey : lit(grey, 0.88)); wing(cx + d * 2, y, d, 0.72 + up, 27, 5, 3.8, d < 0 ? pale : lit(pale, 0.88)) } }
      if (!back) wings()
      curve(p, [[cx, y + 6], [cx + 2, y + 12], [cx - 2 + (t % 2) * 2, y + 17], [cx + 3 - (t % 2) * 2, y + 20]], u => 2.4 * (1 - u) + 0.6, () => dim)
      curve(p, [[cx, y - 3], [cx, y + 7]], u => 3.4 - u, u => (Math.round(u * 60) % 18 < 6 ? dim : grey))
      if (!back) for (const d of [-1, 1]) { const h = d * legs(step), f = d < 0 ? pale : grey; p.line(cx + d * 3, y - 1, cx + d * 5 - 1, y + 7 + h, f, 2); p.line(cx + d * 5 - 1, y + 7 + h, cx + d * 2 - 1, y + 13 + h, f, 1); p.line(cx + d * 5 - 1, y + 7 + h, cx + d * 4 - 1, y + 14 + h, f, 1) }
      if (back) wings()
    }
    const hx = side ? cx + 9 : cx, hy = side ? y - 4 : y - 7
    p.ellipse(hx, hy, 5.4, 5.4, hex('#bfe9ff')); p.ellipse(hx, hy, 4.3, 4.3, back ? hex('#e6f7ff') : WHITE)
    if (back) return
    // It shuts its eyes as it goes.
    const shut = t === 3
    for (const u of side ? [2] : [-3, 1]) p.rect(hx + u, hy - (shut ? 0 : 2), 2, shut ? 1 : 3, hex('#2c5fa8'))
  }, spark(p, view, step) {
    const t = step % 4, side = view === 'side', hx = side ? 44 : 30, hy = side ? 25 : 22
    for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4 + (t % 2) * 0.39, r = 8 + (i + t) % 2; p.set(hx + Math.cos(a) * r - 0.5, hy + Math.sin(a) * r - 0.5, hex('#d6f4ff')) }
    // Lines of it go missing.
    if (t === 3) for (let y = 2; y < p.h; y += 4) for (let x = 0; x < p.w; x++) if (Math.abs(x - hx) + Math.abs(y - hy) > 8) p.set(x, y, INK, 0)
  } },

  /** Bone-white and ribbed all the way up, with a prow for a nose, two horns and a small cross blue eye, ploughing along in its own broken ice. A polar bear has been carried off on its head. */
  polarKraken: { w: 64, h: 62, body: 31, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = step % 4, s = legs(step), bone = hex('#ddd3bd'), rib = hex('#a5967c'), deep = hex('#6d6151'), ice = hex('#cfeaf7'), berg = hex('#86bbdf'), sea = hex('#39508c')
    const coil = (pts: Spot[], r0: number, r1: number) => {
      for (let i = 0; i <= 80; i++) { const u = i / 80, [x, y] = along(pts, u), r = r0 + (r1 - r0) * u, band = (i + t * 2) % 8, f = band < 2 ? rib : bone; p.ellipse(x, y, r, r, (a, b) => (b > 57 ? null : a < x - r * 0.45 ? lit(f, band < 2 ? 1 : 1.2) : a > x + r * 0.45 ? lit(f, 0.74) : f)) }
    }
    const floe = (x: number, y: number, w: number, tilt: number, i: number) => { const b = (i + t) % 2; p.poly([[x, y + b], [x + w * 0.4, y - 2 + b - tilt], [x + w, y + b - tilt], [x + w * 0.9, 60], [x + w * 0.1, 60]], berg); p.poly([[x, y + b], [x + w * 0.4, y - 2 + b - tilt], [x + w, y + b - tilt], [x + w * 0.7, y + 3 + b]], ice); p.line(x + w * 0.7, y + 3 + b, x + w * 0.62, 59, lit(berg, 0.78)) }
    const bear = (x: number, y: number) => {
      const fur = hex('#fff6e2'), shade = hex('#d8c8a6'), n = t % 2
      if (side) { p.rect(x - 4, y - 5, 7, 4, fur); p.rect(x - 4, y - 2, 7, 1, shade); p.rect(x - 4 + n, y - 1, 2, 1, fur); p.rect(x + 1 - n, y - 1, 2, 1, fur); p.rect(x + 2, y - 7 + n, 4, 3, fur); p.set(x + 2, y - 8 + n, shade); p.set(x + 4, y - 6 + n, INK); p.set(x + 6, y - 5 + n, INK); return }
      p.rect(x - 3, y - 4, 7, 4, fur); p.rect(x - 3, y - 1, 7, 1, shade); p.rect(x - 2, y - 8 + n, 5, 4, fur); p.set(x - 2, y - 9 + n, shade); p.set(x + 2, y - 9 + n, shade)
      if (back) p.set(x, y - 2, shade); else { p.set(x - 1, y - 7 + n, INK); p.set(x + 1, y - 7 + n, INK); p.set(x, y - 6 + n, INK) }
    }
    const horn = (x: number, y: number, u: number, v: number, w = 3) => { p.line(x, y, x + u * 0.6, y + v * 0.6, rib, w); p.line(x + u * 0.5, y + v * 0.5, x + u, y + v, lit(bone, 1.2), Math.max(1, w - 1)) }
    p.poly([[3, 56], [61, 56], [59, 61], [5, 61]], sea)
    const nod = t % 2
    if (side) {
      floe(12, 53, 14, 3, 1); floe(38, 54, 14, 2, 0)
      coil([[7, 56], [10, 42 - s], [17, 37 - s], [23, 44], [24, 66]], 4, 6.5)
      coil([[30, 60], [23, 47], [22, 35 + nod], [29, 26 + nod], [37, 24 + nod]], 9.5, 8.5)
      const y = 24 + nod
      p.poly([[29, y - 6], [35, y - 11], [46, y - 9], [57, y - 9], [61, y - 5], [60, y + 1], [53, y + 2], [50, y + 9], [42, y + 13], [33, y + 10]], (a, b) => (b < y - 6 ? lit(bone, 1.2) : a + b * 0.8 > 72 ? lit(bone, 0.8) : bone))
      p.poly([[33, y + 6], [42, y + 13], [50, y + 9], [51, y + 5], [42, y + 8]], rib)
      p.line(43, y + 6, 53, y + 2, deep, 1); p.line(53, y + 2, 59, y + 1, deep, 1); p.set(58, y - 4, deep)
      horn(40, y - 9, 2, -6); horn(47, y - 8, 4, -6)
      // The eye, under a heavy lid.
      p.rect(44, y - 3, 5, 3, deep); p.rect(46, y - 2, 2, 2, hex('#6fd0ff')); p.line(42, y - 5, 49, y - 2, rib, 1); p.line(38, y - 2, 40, y + 3, rib, 1)
      bear(31, y - 7)
      p.rect(6, 58, 52, 3, sea); floe(2, 55, 13, 0, 0); floe(18, 56, 17, 0, 1); floe(34, 56, 15, 1, 0); floe(46, 55, 15, 7, 1); p.line(51, 54, 55, 50, berg); p.line(55, 50, 56, 47, berg); p.line(41, 53, 45, 51, berg)
      return
    }
    const flip = (pts: Spot[]): Spot[] => pts.map(([x, y]) => [back ? 64 - x : x, y])
    floe(8, 53, 14, 1, 1); floe(42, 53, 14, 0, 0)
    coil(flip([[42, 58], [45, 45 + s], [51, 40 + s], [57, 46], [57, 66]]), 6.5, 4.5); coil(flip([[20, 58], [15, 48 - s], [9, 47 - s], [5, 62]]), 5, 2.5)
    const y = 25 + nod
    if (back) {
      horn(23, y - 7, -5, -5); horn(39, y - 7, 5, -5); orb(p, 32, y - 1, 11, 10, bone)
      coil([[32, y + 2], [31 + s, 38], [32, 70]], 9, 11.5)
      for (let i = 0; i < 8; i++) p.rect(31, y + 1 + i * 4 + (t % 2), 2, 2, i % 2 ? deep : rib)
      bear(32, y - 9)
    } else {
      coil([[32, 60], [31 + s, 42], [32, y + 4]], 11.5, 9)
      horn(22, y - 6, -5, -5); horn(40, y - 6, 5, -5)
      p.poly([[24, y - 10], [40, y - 10], [44, y - 3], [41, y + 6], [38, y + 13], [26, y + 13], [23, y + 6], [20, y - 3]], (a, b) => (b < y - 6 || a < 25 ? lit(bone, 1.2) : a > 38 ? lit(bone, 0.76) : bone))
      // The nose is as broad as a boat, and hangs over the mouth.
      p.rect(25, y + 9, 14, 2, deep); orb(p, 32, y + 3, 9.5, 6.4, bone); p.rect(28, y + 4, 2, 1, deep); p.rect(35, y + 4, 2, 1, deep)
      for (const u of [27, 34]) { p.poly([[u - 1, y - 2], [u + 1, y - 11], [u + 2, y - 11], [u + 4, y - 2]], a => (a > u + 1 ? deep : a > u ? rib : lit(bone, 1.4))) }
      for (const q of [-1, 1]) { const x = q < 0 ? 23 : 37; p.rect(x, y - 4, 4, 3, deep); p.rect(x + 1, y - 3, 2, 2, hex('#6fd0ff')); p.line(32 + q * 10 - (q > 0 ? 1 : 0), y - 6, 32 + q * 4 - (q > 0 ? 1 : 0), y - 3, rib, 1) }
      bear(32, y - 10)
    }
    p.rect(6, 58, 52, 3, sea); floe(3, 56, 14, 0, 0); floe(16, 56, 16, 1, 1); floe(31, 57, 16, 0, 0); floe(46, 55, 15, 1, 1)
  } },

  /** On foot, in brass armor all hooks over black mail, a horse's skull for a visor and wings of brass on the helm; the great sword goes point down like a cane, and the black shield has a violet mark. */
  knightOfStromgald: { w: 46, h: 51, body: 34, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 23, foot = 49, s = legs(step), brass = hex('#c39c43'), gold = hex('#efd888'), dull = hex('#7d6029'), mail = hex('#262233'), violet = hex('#9c8ae0'), bone = hex('#f0e8cf'), dip = sink(step), hip = foot - 13, top = hip - 11 + dip
    const spike = (x: number, y: number, u: number, v: number) => { p.line(x, y, x + u * 0.55, y + v * 0.4, brass, 2); p.line(x + u * 0.5, y + v * 0.4, x + u, y + v, gold, 1) }
    const leg = (x: number, lift: number, f: number) => { p.rect(x, hip, 5, 13 - lift, lit(mail, f)); p.rect(x, hip + 5 - lift, 5, 6, slab(lit(brass, f), x, 5)); p.rect(x + 1, hip + 4 - lift, 3, 1, lit(gold, f)); p.rect(x, foot - 1 - lift, side ? 7 : 5, 2, lit(dull, f)) }
    const shield = (x: number, y: number, w: number, sign: boolean) => {
      p.poly([[x, y + 1], [x + w, y - 1], [x + w, y + 11], [x + w * 0.55, y + 18], [x, y + 11]], brass); p.poly([[x + 1.2, y + 2.4], [x + w - 1, y + 0.6], [x + w - 1, y + 10.6], [x + w * 0.55, y + 16], [x + 1.2, y + 10.4]], sign ? hex('#17141f') : hex('#4a3b2a'))
      if (sign && w < 9) { p.line(x + w - 2, y + 2, x + 2, y + 9, violet); p.line(x + 2, y + 9, x + w - 2, y + 8, violet); p.line(x + w - 2, y + 2, x + w - 2, y + 13, violet) } else if (sign) { p.line(x + w * 0.55, y + 2, x + 2, y + 9, violet); p.line(x + w * 0.55, y + 2, x + w - 2, y + 8, violet); p.line(x + 2, y + 9, x + w - 2, y + 8, violet); p.line(x + w * 0.55, y + 5, x + w * 0.55, y + 14, violet) } else p.line(x + 2, y + 5, x + w - 2, y + 6, dull, 2)
    }
    const sword = (x: number, y: number) => { p.rect(x - 1, y - 2, 3, 2, gold); p.rect(x - 1, y, 3, 3, dull); p.rect(x - 3, y + 3, 7, 2, mail); p.rect(x - 4, y + 4, 2, 2, mail); p.rect(x + 3, y + 4, 2, 2, mail); p.set(x, y + 3, violet); p.rect(x - 1, y + 5, 3, foot - y - 7, STEEL); p.rect(x + 1, y + 5, 1, foot - y - 7, lit(STEEL, 0.72)); p.rect(x, foot - 2, 1, 2, STEEL) }
    const cloth = (x: number, w: number) => { for (let i = 0; i < w; i++) p.rect(x + i, hip - 1, 1, 9 - (i === 0 || i === w - 1 ? 2 : 0) + ((i + step) % 2), i % 2 ? violet : lit(violet, 0.72)) }
    const arm = (x: number, y: number, f: number) => { p.rect(x, y, 4, 3, lit(mail, f)); p.rect(x, y + 2, 4, 3, slab(lit(brass, f), x, 4)); p.rect(x, y + 5, 4, 3, lit(gold, f)) }
    if (side) {
      shield(cx + 4, top + 3, 7, true); leg(cx - 2 - s * 3, s > 0 ? 1 : 0, 0.7); leg(cx - 3 + s * 3, s < 0 ? 1 : 0, 1); cloth(cx + 1 + s, 4)
      p.rect(cx - 5, top, 10, 11, slab(mail, cx - 5, 10)); p.rect(cx - 1, top + 1, 6, 6, slab(brass, cx - 1, 6)); p.rect(cx, top + 7, 5, 3, dull); p.rect(cx - 5, hip - 2 + dip, 10, 2, INK); p.rect(cx + 3, hip - 2 + dip, 2, 1, gold); p.rect(cx - 2, hip - 2 + dip, 1, 1, gold)
      spike(cx - 4, top, -7, -5); spike(cx - 2, top, -4, -8)
      arm(cx - 2 + s, top + 3, 1); orb(p, cx - 1, top + 2, 5, 3.6, brass); p.rect(cx - 4, top + 3, 6, 1, dull); sword(cx + s, top + 9)
    } else {
      leg(cx - 6, s > 0 ? 2 : 0, 1); leg(cx + 1, s < 0 ? 2 : 0, 0.8); cloth(cx - 3 + (s > 0 ? 1 : 0), 5)
      const l = back ? 1 : -1
      for (const d of [-1, 1]) { spike(cx + d * 9 - (d > 0 ? 1 : 0), top + 1, d * 8, -3); spike(cx + d * 7 - (d > 0 ? 1 : 0), top, d * 5, -8) }
      p.rect(cx - 6, top, 12, 11, slab(mail, cx - 6, 12)); p.poly([[cx - 6, top + 1], [cx + 6, top + 1], [cx + 5, top + 6], [cx - 5, top + 6]], slab(brass, cx - 6, 12))
      if (back) { p.rect(cx - 1, top + 1, 2, 8, dull); p.line(cx - 4, top + 3, cx - 1, top + 5, gold); p.line(cx + 3, top + 3, cx, top + 5, gold) } else { p.rect(cx - 3, top + 6, 6, 3, slab(brass, cx - 3, 6)); p.line(cx - 4, top + 6, cx, top + 4, mail); p.line(cx + 3, top + 6, cx, top + 4, mail); p.rect(cx - 1, top + 7, 2, 1, dull) }
      p.rect(cx - 6, hip - 2 + dip, 12, 2, INK); for (const u of [-5, -1, 3]) p.rect(cx + u, hip - 2 + dip, 2, 1, gold)
      const lift = s > 0 ? -1 : 0
      arm(cx - l * 10 - 2, top + 3, 0.8); if (!back) shield(cx + 6, top + 4 - s, 12, true)
      arm(cx + l * 10 - 2, top + 3 + lift, 1); sword(cx + l * 10 - 1, top + 9 + lift)
      if (back) shield(cx - 18, top + 4 - s, 11, false)
      for (const d of [-1, 1]) { orb(p, cx + d * 8, top + 2, 4.4, 3.8, d < 0 ? brass : lit(brass, 0.85)); p.rect(cx + d * 8 - 3, top + 4, 6, 1, dull) }
    }
    // The helm.
    const hx = cx + (side ? 1 : 0), hy = top - 11
    p.rect(hx - 5, hy + 2, 10, 10, slab(mail, hx - 5, 10)); p.rect(hx - 4, hy + 1, 8, 2, brass); p.rect(hx - 5, hy + 3, 10, 1, gold)
    // A wing on either side of it, like a bat's.
    const crest = (d: number) => { const at = (pts: Spot[]) => pts.map(([u, v]): Spot => [hx + d * u, hy + v]); p.poly(at([[3, 6], [4, 0], [7, -3], [12, -6], [10, -2], [8, 0], [8, 2], [6, 3], [5, 7]]), d < 0 ? brass : lit(brass, 0.86)); p.line(hx + d * 5, hy - 1, hx + d * 11, hy - 6, gold, 1) }
    if (side) { p.poly([[hx + 1, hy + 4], [hx - 1, hy - 2], [hx - 5, hy - 5], [hx - 11, hy - 6], [hx - 8, hy - 3], [hx - 7, hy], [hx - 4, hy + 1], [hx - 4, hy + 6]], brass); p.line(hx - 1, hy - 2, hx - 10, hy - 6, gold, 1) } else { crest(-1); crest(1) }
    if (back) { for (let i = 0; i < 3; i++) p.rect(hx - 4 + i * 3, hy + 5, 1, 6, dull); p.rect(hx - 1, hy + 1, 2, 3, dull); return }
    if (side) { p.poly([[hx, hy + 3], [hx + 5, hy + 3], [hx + 8, hy + 11], [hx + 6, hy + 14], [hx + 3, hy + 13], [hx + 1, hy + 8]], bone); p.line(hx + 2, hy + 9, hx + 4, hy + 13, dull); p.rect(hx + 2, hy + 5, 4, 2, INK); p.set(hx + 4, hy + 5, violet); p.rect(hx + 6, hy + 10, 1, 2, INK); p.rect(hx + 1, hy, 2, 3, violet); return }
    p.poly([[hx - 4, hy + 3], [hx + 4, hy + 3], [hx + 3, hy + 10], [hx + 2, hy + 14], [hx - 2, hy + 14], [hx - 3, hy + 10]], slab(bone, hx - 4, 8))
    p.rect(hx - 4, hy + 5, 2, 2, INK); p.rect(hx - 2, hy + 6, 1, 2, INK); p.rect(hx + 2, hy + 5, 2, 2, INK); p.rect(hx + 1, hy + 6, 1, 2, INK); p.set(hx - 3, hy + 6, violet); p.set(hx + 2, hy + 6, violet); p.rect(hx - 1, hy + 10, 1, 3, INK); p.rect(hx + 1, hy + 10, 1, 3, INK)
    p.rect(hx - 1, hy - 2, 2, 4, violet); p.rect(hx - 1, hy - 2, 1, 2, lit(violet, 1.5))
  } },

  /** Grizzled fur, a stitched hide for a waistcoat and olive sleeves, brown in the face with its lower teeth out; it scratches its head and can't think where the hunters went. */
  karplusanYeti: { w: 48, h: 46, body: 29, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = step % 4, s = legs(step), cx = 24, foot = 44, fur = hex('#a9adb3'), snow = hex('#e3e6e8'), dark = hex('#666b76'), hide = hex('#c07848'), olive = hex('#8f9a62'), face = hex('#7d5238'), claw = hex('#e8dcc0'), y = foot - 17 + sink(step)
    const shag = (x: number, yy: number, w: number, h: number, seed: number) => { for (let i = 0; i < w; i++) { const g = grain(i, seed); p.rect(x + i, yy, 1, h - 1 + Math.floor(g * 3), i % 3 === 2 ? dark : g > 0.6 ? snow : fur) } }
    const paw = (x: number, yy: number, f: RGB) => { p.ellipse(x, yy, 3.6, 3, f); for (const u of [-3, -1, 1]) p.rect(x + u, yy + 2, 1, 2, claw) }
    const leg = (x: number, lift: number, f: RGB) => { p.rect(x, y + 6, 8, foot - y - 7 - lift, f); shag(x, y + 7, 8, foot - y - 9 - lift, x); p.rect(x - 1, foot - 2 - lift, side ? 11 : 9, 3, dark); for (const u of side ? [7, 9] : [0, 3, 6]) p.rect(x + u, foot - lift, 1, 1, claw) }
    const scratch = t % 2 ? 2 : 0, coat: Fill = (x, v) => (x % 3 === 2 ? dark : grain(x, Math.floor(v / 5)) > 0.6 ? snow : fur)
    if (side) {
      leg(cx - 4 - s * 3, s > 0 ? 1 : 0, dark)
      // The far arm, up behind its head.
      curve(p, [[cx + 4, y - 3], [cx + 10, y - 5]], () => 3, () => lit(olive, 0.7)); curve(p, [[cx + 10, y - 9], [cx + 9 - scratch, y - 20]], () => 2.6, () => dark)
      leg(cx - 5 + s * 3, s < 0 ? 1 : 0, fur)
      orb(p, cx - 1, y + 1, 11, 11, fur); p.poly([[cx + 1, y - 8], [cx + 8, y - 4], [cx + 10, y + 4], [cx + 6, y + 10], [cx + 1, y + 9]], slab(hide, cx + 1, 10)); p.line(cx + 6, y - 3, cx + 8, y + 5, lit(hide, 0.55))
      shag(cx - 12, y - 2, 6, 9, 5); shag(cx - 9, y - 8, 14, 5, 7)
      curve(p, [[cx - 1, y - 4], [cx - 2 - s, y + 2]], () => 4, () => (x, _y) => (x < cx - 3 ? lit(olive, 1.15) : olive)); curve(p, [[cx - 2 - s, y + 4], [cx + 1 - s * 3, y + 8]], () => 3.6, () => (x, v) => (x % 3 === 0 ? dark : grain(x, Math.floor(v / 5)) > 0.4 ? snow : fur)); paw(cx + 2 - s * 3, y + 10, face)
    } else {
      leg(cx - 9, s > 0 ? 2 : 0, fur); leg(cx + 2, s < 0 ? 2 : 0, dark)
      // One arm hangs, the other goes to its head.
      const m = (u: number) => cx + (back ? -u : u)
      curve(p, [[m(9), y - 3], [m(17), y - 6]], () => 3.6, () => (_x, v) => (v < y - 6 ? lit(olive, 1.15) : olive))
      curve(p, [[m(17), y - 9], [m(17), y - 14], [m(11 - scratch * 0.5), y - 21]], () => 3, () => coat)
      p.line(m(-10) - 3, y - 6, m(-13) - 3, y + 1, olive, 6); p.line(m(-13) - 3, y + 2, m(-14) - 3, y + 7 + s, fur, 6); shag(m(-14) - 3, y + 3, 7, 5 + s, 3); paw(m(-14), y + 10 + s, face)
      orb(p, cx, y + 1, 11.5, 11, fur)
      if (back) { shag(cx - 10, y - 7, 20, 6, 2); shag(cx - 9, y - 1, 18, 6, 4); shag(cx - 8, y + 5, 16, 5, 6) } else {
        p.poly([[cx - 7, y - 7], [cx + 7, y - 7], [cx + 8, y + 3], [cx + 5, y + 10], [cx - 5, y + 10], [cx - 8, y + 3]], slab(hide, cx - 8, 16)); p.rect(cx, y - 4, 1, 13, lit(hide, 0.5)); for (let i = 0; i < 4; i++) p.rect(cx - 1, y - 2 + i * 3, 3, 1, lit(hide, 0.5))
        shag(cx - 11, y - 8, 8, 5, 2); shag(cx + 3, y - 8, 8, 5, 9)
      }
    }
    // A mop of hair, and a face mostly brow and jaw.
    const hx = cx + (side ? 6 : 0), hy = y - 13
    orb(p, hx, hy, 9, 8, fur)
    for (let i = 0; i < (side ? 7 : 9); i++) { const a = -Math.PI + i * Math.PI / 8, r = 9 + (i % 2) * 2.6; p.line(hx + Math.cos(a) * 5, hy + Math.sin(a) * 4, hx + Math.cos(a) * r, hy + Math.sin(a) * r * 0.86, i % 3 === 0 ? snow : i % 3 === 1 ? fur : lit(fur, 0.82), 2) }
    if (back) shag(hx - 8, hy - 3, 16, 10, 8)
    else if (side) {
      p.poly([[hx, hy - 3], [hx + 6, hy - 3], [hx + 10, hy + 3], [hx + 9, hy + 8], [hx + 2, hy + 8]], face); p.rect(hx + 1, hy - 3, 7, 2, lit(face, 0.6)); p.rect(hx + 5, hy - 1, 2, 2, WHITE); p.set(hx + 6, hy - 1, INK); p.rect(hx + 8, hy + 1, 3, 2, lit(face, 0.6)); p.rect(hx + 5, hy + 5, 5, 1, INK); p.rect(hx + 8, hy + 3, 1, 2, claw); p.rect(hx + 6, hy + 6, 4, 2, lit(face, 1.2)); shag(hx - 3, hy + 1, 4, 7, 11)
    } else {
      p.ellipse(hx, hy + 2, 6.6, 6.2, face); p.rect(hx - 5, hy - 2, 10, 2, lit(face, 0.6)); p.rect(hx - 4, hy, 3, 2, WHITE); p.rect(hx + 1, hy, 3, 2, WHITE)
      // Its eyes go up to the hand.
      p.rect(hx - 2, hy, 1, 1 + (t % 2), INK); p.rect(hx + 3, hy, 1, 1 + (t % 2), INK); p.rect(hx - 2, hy + 2, 4, 2, lit(face, 0.6)); p.rect(hx - 4, hy + 6, 8, 1, INK); p.rect(hx - 4, hy + 4, 1, 2, claw); p.rect(hx + 3, hy + 4, 1, 2, claw); p.rect(hx - 3, hy + 7, 6, 1, lit(face, 1.2))
      shag(hx - 9, hy, 3, 8, 11); shag(hx + 6, hy, 3, 8, 12)
    }
    // The hand that scratches, over the hair.
    const q = cx + (side ? 10 - scratch : (back ? -1 : 1) * (9 - scratch))
    p.ellipse(q, y - 22, 3.4, 2.8, face); for (const u of [-3, -1, 1]) p.rect(q + u, y - 21, 1, 3, claw)
  } },

  /** A mother in rust-red wool down to her knees, with a topknot, a ringed trunk and tusks that go out and come back again; her calf walks behind and holds on to her tail. */
  woollyMammoths: { w: 64, h: 50, body: 31, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), t = step % 4, dip = sink(step), foot = 48, wool = hex('#b2502f'), dark = hex('#6d2b20'), red = hex('#8c3b27'), tan = hex('#c46a45'), horn = hex('#efe1bd'), toe = hex('#e4d3b0'), pink = hex('#e08d80')
    const trunk = (pts: Spot[], r0: number, r1: number) => { for (let i = 0; i <= 48; i++) { const u = i / 48, [x, y] = along(pts, u), r = r0 + (r1 - r0) * u; p.ellipse(x, y, r, r, i % 8 < 2 ? red : a => (a > x + r * 0.35 ? lit(tan, 0.78) : tan)) } const [x, y] = along(pts, 1); p.ellipse(x, y, r1 * 0.9, r1 * 0.9, pink) }
    const tusk = (pts: Spot[], f: RGB) => curve(p, pts, u => 2.1 - u * 1.2, () => f)
    const foots = (x: number, w: number, y: number, lift: number, f: RGB) => { p.rect(x, y, w, foot - y - lift, f); for (let i = 0; i < w; i += 3) p.rect(x + i, foot - 1 - lift, 2, 2, toe); p.rect(x, foot - lift - 2, w, 1, lit(f, 0.7)) }
    // A mop on the crown that falls over the brow, with a tuft or two that won't lie down.
    const knot = (x: number, y: number, r: number) => {
      for (const i of [-1, 0, 1]) p.line(x + i * r * 0.2, y - r * 0.3, x + i * r * 0.36 + ((t + i) % 2 ? 1 : 0), y - r * (i ? 0.62 : 0.78), lit(wool, i ? 1 : 1.25), 2)
      const w = Math.round(r * 0.72); for (let u = -w; u <= w; u++) { const f = u / w, h = Math.sqrt(1 - f * f * 0.86) * r * 0.42; p.rect(x + u, y - h, 1, h + r * 0.12 + (u & 1 ? 2 : 0) + Math.abs(f) * r * 0.22, u % 3 === 0 ? lit(wool, 1.36) : u % 3 === 1 ? lit(wool, 1.18) : wool) }
    }
    // The calf, a ball of wool with legs.
    const calf = (x: number, v: BeastView) => {
      const n = -s, y = foot - 10 + (step % 2 ? 0 : 1), light = lit(wool, 1.16)
      if (v !== 'front') { p.ellipse(x, y - 1, 8.4, 6.4, dark); p.ellipse(x + (v === 'side' ? 5 : 0), y - 6, 6.8, 6.6, dark) }
      if (v === 'side') { foots(x - 5 - n, 3, y + 3, n > 0 ? 1 : 0, red); foots(x + 3 + n, 3, y + 3, n < 0 ? 1 : 0, red); orb(p, x, y, 7.5, 6, light); fringe(p, x - 6, x + 6, () => y + 1, y + 7, light, n); orb(p, x + 5, y - 5, 5, 5, light); knot(x + 4, y - 9, 5); p.line(x + 1, y - 5, x + 2, y - 2, red, 2); p.rect(x + 7, y - 6, 1, 2, INK); for (const [u, f] of [[1, dark], [0, tan]] as [number, RGB][]) { p.line(x + 9, y - 4 + u, x + 12, y - 5 + u, f, 2 + u); p.line(x + 12, y - 5, x + 13, y - 10, f, 2 + u) }; return }
      foots(x - 5, 4, y + 3, n > 0 ? 1 : 0, red); foots(x + 2, 4, y + 3, n < 0 ? 1 : 0, red); orb(p, x, y, 7, 6, light); fringe(p, x - 6, x + 6, () => y + 1, y + 7, light, n)
      orb(p, x, y - 5, 5.6, 5, light); knot(x, y - 9, 5)
      if (v === 'back') { p.line(x, y - 1, x + n, y + 4, dark, 1); return }
      p.rect(x - 7, y - 6, 2, 4, red); p.rect(x + 5, y - 6, 2, 4, red); p.rect(x - 4, y - 5, 1, 2, INK); p.rect(x + 3, y - 5, 1, 2, INK); p.line(x - 1, y - 3, x - 1 + n, y + 4, tan, 3); p.rect(x - 1, y, 3, 1, red); p.rect(x - 1 + n, y + 5, 3, 1, pink)
    }
    if (side) {
      const y = 27 + dip
      for (const [x, d, f] of [[25, -s, dark], [43, s, dark], [22, s, red], [39, -s, red]] as [number, number, RGB][]) foots(x + d * 2, 7, y + 7, d > 0 ? 1 : 0, f)
      p.line(21, y - 4, 19, y + 4, dark, 2)
      orb(p, 33, y, 14, 11, wool); orb(p, 40, y - 5, 9, 9, wool)
      fringe(p, 20, 47, x => y + 1 - Math.abs(x - 33) * 0.2, y + 14, wool, s)
      // She carries her head high.
      const hx = 47, hy = y - 8
      tusk([[hx + 5, hy + 8], [hx + 8, hy + 17], [hx + 13, hy + 17], [hx + 14, hy + 9]], lit(horn, 0.78))
      orb(p, hx, hy, 8, 9, wool); knot(hx - 1, hy - 7, 8); fringe(p, hx - 6, hx + 5, () => hy + 5, hy + 15, wool, -s)
      trunk([[hx + 5, hy + 1], [hx + 8, hy + 9], [hx + 7 + s, hy + 19], [hx + 9 + s * 2, hy + 24]], 4, 2)
      p.rect(hx + 3, hy - 3, 2, 2, INK); p.set(hx + 3, hy - 3, WHITE); p.line(hx + 2, hy - 5, hx + 5, hy - 5, dark)
      p.ellipse(hx - 4, hy + 2, 3, 4.6, red); p.ellipse(hx - 4, hy + 1, 1.8, 3.2, lit(red, 1.2))
      tusk([[hx + 2, hy + 8], [hx + 5, hy + 18], [hx + 10, hy + 20], [hx + 13, hy + 13]], horn)
      calf(10, 'side')
      return
    }
    const cx = back ? 33 : 29, y = 26 + dip
    if (!back) calf(54, 'front')
    foots(cx - 10, 8, y + 8, s > 0 ? 2 : 0, red); foots(cx + 2, 8, y + 8, s < 0 ? 2 : 0, dark)
    if (back) { tusk([[cx - 8, y], [cx - 16, y + 8], [cx - 19, y + 12]], lit(horn, 0.85)); tusk([[cx + 8, y], [cx + 16, y + 8], [cx + 19, y + 12]], lit(horn, 0.75)) }
    orb(p, cx, y + 1, 13.5, 12, wool); fringe(p, cx - 13, cx + 13, x => y + 2 - Math.abs(x - cx) * 0.3, y + 15, wool, s)
    if (back) {
      orb(p, cx, y - 11, 8, 7, wool); knot(cx, y - 16, 8); orb(p, cx, y - 2, 12.5, 9, wool); p.line(cx + 1, y - 6, cx - 5, y + 2, dark, 2)
      calf(cx - 8, 'back'); return
    }
    const hy = y - 7
    p.ellipse(cx - 10, hy + 2, 3.4, 5.4, red); p.ellipse(cx + 10, hy + 2, 3.4, 5.4, dark)
    orb(p, cx, hy, 9.6, 10, wool); knot(cx, hy - 7, 10); fringe(p, cx - 8, cx + 8, () => hy + 5, hy + 15, wool, -s)
    p.rect(cx - 7, hy - 2, 2, 2, INK); p.rect(cx + 5, hy - 2, 2, 2, INK); p.set(cx - 7, hy - 2, WHITE); p.set(cx + 5, hy - 2, WHITE); p.line(cx - 8, hy - 4, cx - 5, hy - 5, dark); p.line(cx + 7, hy - 4, cx + 4, hy - 5, dark)
    for (const d of [-1, 1]) tusk([[cx + d * 6, hy + 7], [cx + d * 11, hy + 14], [cx + d * 18, hy + 19], [cx + d * 19, hy + 23], [cx + d * 12, hy + 23], [cx + d * 7, hy + 21]], d < 0 ? horn : lit(horn, 0.84))
    trunk([[cx, hy - 1], [cx, hy + 9], [cx - s, hy + 18], [cx - 5 - s * 2, hy + 24]], 4.4, 2.4)
  } },
} satisfies Record<string, Beast>
