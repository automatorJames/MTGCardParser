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
/** A smooth way through some points, as so many more of them. */
const curve = (at: Pt[], n = 6): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}
/** A number from 0 to 1 that is always the same for the same pixel. */
const speck = (x: number, y: number) => { const n = Math.sin(Math.floor(x) * 127.1 + Math.floor(y) * 311.7) * 43758.5453; return n - Math.floor(n) }
/** The sky of Nyx: deep blue with drifts of violet and teal, and stars that come and go. */
const nyx = (step: number): Fill => (x, y) => {
  const r = speck(x, y)
  if (r > 0.972) return (Math.floor(r * 4000) + step) % 4 ? WHITE : hex('#9fb2ee')
  const t = Math.sin(x * 0.21 + y * 0.13) + Math.sin(y * 0.24 - x * 0.1)
  return t > 1.15 ? hex('#5a3d8c') : t > 0.65 ? hex('#3a2f74') : t < -1.2 ? hex('#1f5a72') : t < -0.75 ? hex('#1e3d66') : hex('#1c2150')
}

export const BORNOFTHEGODS = {
  /** A lion king with a pale windblown mane and a white mark under his eye, gold spikes and a blue gem for a crown: a broad golden sword held straight out, a round bronze shield on the other arm, and a blue sash over his shoulder that flies out behind. */
  brimaz: { w: 108, h: 72, body: 46, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 47 : 54, e = back ? -1 : 1, s = legs(step), d = sink(step), w = [0, 1.8, 0, -1.8][step % 4], X = (u: number) => cx + e * u
    const fur = hex('#b98c56'), dun = hex('#8a6238'), mane = hex('#e0c489'), cream = hex('#f7e9c3'), lock = hex('#a98450'), gold = hex('#eba92f'), shine = hex('#ffe38a'), bronze = hex('#b4682a'), blue = hex('#3f57b8'), deep = hex('#26337c'), gem = hex('#58b4ff'), hide = hex('#5a3a2c')
    const weave: Fill = (x, y) => ((x + y * 2) % 11 < 1 && x % 3 ? gold : (x + y) % 7 < 2 ? lit(blue, 1.2) : blue)
    const sword = (q: Pixels, [x, y]: Pt, k: number) => {
      bar(q, [x - k * 4, y + 0.6], [x + k * 4, y - 0.6], 2.6, hide); q.ellipse(x - k * 5, y + 1, 1.8, 1.8, gold)
      q.poly([[x + k * 7, y - 4], [x + k * 12, y - 4.4], [x + k * 23, y - 6], [x + k * 30, y - 4], [x + k * 23, y + 0.5], [x + k * 12, y + 2.6], [x + k * 7, y + 3]], gold)
      q.poly([[x + k * 11, y - 4.4], [x + k * 23, y - 6], [x + k * 30, y - 4], [x + k * 12, y - 2]], shine)
      q.poly([[x + k * 4, y - 6], [x + k * 7, y - 6], [x + k * 11, y - 1], [x + k * 7, y + 4.4], [x + k * 4, y + 4.4]], lit(gold, 0.82)); q.rect(x + k * 7 - 1.5, y - 2, 3, 2, gem)
    }
    const shield = (q: Pixels, x: number, y: number, rx: number) => { q.ellipse(x, y, rx, 12, bronze); q.ellipse(x, y, rx - 1.6, 10.4, ball(hex('#d98d3c'), x, y, rx, 12)); q.ellipse(x, y, rx * 0.45, 5, bronze); q.ellipse(x - 0.5, y - 0.5, rx * 0.3, 3.4, gold) }
    const leg = (q: Pixels, at: Pt[], far: boolean) => { limb(q, at, 8, far ? lit(hide, 0.75) : (x, y) => ((x + y) % 4 === 0 || (x - y + 99) % 4 === 0 ? bronze : hide), 5.4); const [x, y] = at[at.length - 1]; limb(q, [[x, y - 4], [x, y]], 5, far ? dun : fur); bar(q, [x - 3, y - 4], [x + 3, y - 4], 2, far ? lit(gold, 0.6) : gold); return [x, y] as Pt }
    const paw = (q: Pixels, [x, y]: Pt, k: number, f: RGB) => { q.poly([[x - 4 + k, y + 4], [x - 3, y], [x + 3 + k, y], [x + 4 + k * 2, y + 4]], f); for (const u of [-2, 1]) q.rect(x + u + k * 1.6, y + 3, 1, 1, INK) }
    // The sash's two loose ends, which the wind has got hold of.
    const tails = (q: Pixels, x: number, y: number, k: number, long: number) => {
      limb(q, curve([[x, y + 3], [x + k * long * 0.4, y + 9 - w], [x + k * long * 0.75, y + 7 + w], [x + k * long, y + 11 - w]]), 5.6, deep, 2)
      limb(q, curve([[x, y], [x + k * long * 0.4, y + 3 + w], [x + k * long * 0.75, y - 1 - w], [x + k * long * 1.08, y + 2 + w]]), 5, weave, 2)
    }
    if (side) {
      const hx = cx + 4, hy = 22 + d
      shield(p, cx - 11, 42 + d - s, 9)
      const far = leg(p, [[cx, 48 + d], [cx + 2 - s * 5, 56 + d], [cx - s * 6, 64 - (s < 0 ? 1 : 0)]], true); paw(p, far, 2, lit(fur, 0.65))
      before(p, q => { const n = leg(q, [[cx, 48 + d], [cx + 3 + s * 5, 56 + d], [cx + s * 6, 64 - (s > 0 ? 1 : 0)]], false); paw(q, n, 2, fur) })
      before(p, q => tails(q, cx - 4, 47 + d, -1, 30))
      before(p, q => q.poly([[cx - 7, 30 + d], [cx + 6, 30 + d], [cx + 8, 37 + d], [cx + 5, 47 + d], [cx - 5, 47 + d], [cx - 8, 38 + d]], slab(fur, cx - 8, 16)))
      before(p, q => { q.poly([[cx - 10, 31 + d], [cx - 3, 29 + d], [cx + 2, 38 + d], [cx + 8, 41 + d], [cx + 7, 45 + d], [cx - 9, 45 + d]], weave) })
      before(p, q => { q.poly([[cx - 6, 43 + d], [cx + 6, 42 + d], [cx + 6, 50 + d], [cx - 6, 50 + d]], slab(bronze, cx - 6, 13)); for (const u of [-3, 1, 5]) { q.rect(cx + u, 44 + d, 2, 2, shine); q.rect(cx + u - 2, 48 + d, 2, 2, gold) } })
      before(p, q => {
        for (let i = 0; i < 7; i++) limb(q, curve([[hx - 3, hy - 7 + i * 2.6], [hx - 11, hy - 9 + i * 3], [hx - 19 + Math.abs(i - 2) * 1.5, hy - 9 + i * 3.5 + Math.sin(i * 2 + step * 1.57) * 1.2]]), 5, i % 2 ? mane : lock, 1.4)
        q.ellipse(hx - 3, hy + 1, 9, 11, ball(mane, hx - 3, hy + 1, 9, 11))
        q.poly([[hx - 6, hy + 6], [hx + 8, hy + 5], [hx + 9, hy + 9], [hx + 5, hy + 14], [hx - 2, hy + 12]], cream); for (let i = 0; i < 3; i++) q.line(hx - 3 + i * 4, hy + 8, hx - 1 + i * 2.4, hy + 13, lock)
      })
      before(p, q => { q.poly([[hx - 2, hy - 6], [hx + 4, hy - 7], [hx + 7, hy - 3], [hx + 11, hy - 1], [hx + 11, hy + 3], [hx + 8, hy + 6], [hx, hy + 6]], fur); q.poly([[hx + 5, hy + 2], [hx + 11, hy + 2], [hx + 10, hy + 6], [hx + 5, hy + 7]], cream) })
      p.rect(hx + 9, hy - 1, 3, 2, hex('#7a3b34')); p.rect(hx + 7, hy + 4, 4, 1, hide); p.rect(hx + 4, hy - 3, 4, 1, dun); p.rect(hx + 5, hy - 2, 2, 2, INK); p.rect(hx + 3, hy + 1, 2, 4, WHITE); p.set(hx + 5, hy + 1, WHITE)
      before(p, q => { for (let i = 0; i < 3; i++) limb(q, curve([[hx + 2 - i * 2.2, hy - 7 + i * 3], [hx - 5, hy - 8 + i * 3.8], [hx - 14 + i * 1.5, hy - 12 + i * 4.6]]), 2.6, i % 2 ? bronze : gold, 1.2) })
      before(p, q => q.poly([[hx + 1, hy - 6], [hx + 2, hy - 11], [hx - 1, hy - 19], [hx + 6, hy - 13], [hx + 8, hy - 7], [hx + 7, hy - 4]], gold)); p.rect(hx + 4, hy - 9, 2, 3, gem); p.line(hx + 1, hy - 16, hx + 3, hy - 12, shine)
      const hand: Pt = [cx + 23, 34 + d + s]
      before(p, q => { limb(q, [[cx - 1, 35 + d], [cx + 10, 37 + d + s], [hand[0] - 2, hand[1]]], 6.4, fur, 5); bar(q, [cx + 11, 37 + d + s], [hand[0] - 3, hand[1]], 7, gold, 5.6); q.rect(cx + 15, 34 + d + s, 2, 2, gem); q.rect(cx + 6, 34 + d, 1, 6, hide) })
      before(p, q => { q.poly([[cx - 4, 36 + d], [cx - 3, 32 + d], [cx + 3, 31 + d], [cx + 8, 35 + d], [cx + 4, 38 + d]], bronze); q.line(cx - 2, 33 + d, cx + 4, 33 + d, gold) })
      before(p, q => sword(q, hand, 1)); before(p, q => q.ellipse(hand[0], hand[1], 3, 3, fur))
      return
    }
    const hx = cx, hy = 22 + d
    const sashEnds = () => before(p, q => tails(q, X(-4), 47 + d, -e, 20))
    const hand: Pt = [X(-21), 34 + d + s]
    const swordArm = () => {
      before(p, q => { limb(q, [[X(-9), 35 + d], [X(-15), 37 + d + s], hand], 6.4, back ? dun : fur, 5); bar(q, [X(-14), 37 + d + s], [X(-19), 35 + d + s], 7, gold, 6); if (!back) q.rect(X(-17) - 1, 35 + d + s, 2, 2, gem) })
      before(p, q => { q.poly([[X(-15), 38 + d], [X(-17), 32 + d], [X(-10), 29 + d], [X(-5), 32 + d], [X(-7), 38 + d]], bronze); q.line(X(-15), 32 + d, X(-9), 31 + d, gold); q.line(X(-15), 33 + d, X(-9), 32 + d, gold) })
      before(p, q => sword(q, hand, -e)); before(p, q => q.ellipse(hand[0], hand[1], 3, 3, fur))
    }
    const shieldArm = () => {
      const y = 43 + d - s
      if (back) { before(p, q => shield(q, X(17), y, 11)); before(p, q => limb(q, [[X(9), 35 + d], [X(14), 40 + d], [X(13), 44 + d - s]], 6, dun)) }
      else { before(p, q => limb(q, [[X(9), 35 + d], [X(14), 42 + d - s]], 6, fur)); before(p, q => shield(q, X(18), y, 11)) }
    }
    if (back) { swordArm(); shieldArm() }
    for (const k of [-1, 1]) { const up = k * s > 0 ? 2 : 0; before(p, q => { const a = leg(q, [[cx + k * 4, 49 + d], [cx + k * 6, 57 + d], [cx + k * 5.5, 64 - up]], false); paw(q, a, 0, back ? dun : fur) }) }
    sashEnds()
    before(p, q => q.poly([[cx - 10, 32 + d], [cx + 10, 32 + d], [cx + 9, 40 + d], [cx + 7, 48 + d], [cx - 7, 48 + d], [cx - 9, 40 + d]], slab(back ? dun : fur, cx - 10, 20)))
    if (!back) { p.rect(cx - 6, 39 + d, 5, 1, dun) }
    before(p, q => q.poly([[X(14), 31 + d], [X(3), 29 + d], [X(-2), 37 + d], [X(-9), 41 + d], [X(-8), 46 + d], [X(4), 45 + d], [X(14), 41 + d]], weave))
    before(p, q => { q.poly([[cx - 8, 43 + d], [cx + 8, 43 + d], [cx + 9, 50 + d], [cx - 9, 50 + d]], slab(bronze, cx - 9, 18)); for (let i = -2; i < 3; i++) { q.rect(cx + i * 3.4 - 1, 44 + d, 2, 2, shine); q.rect(cx + i * 3.4 - 1, 48 + d, 2, 2, gold) } })
    before(p, q => q.poly([[cx - 3, 50 + d], [cx + 3, 50 + d], [cx + 3 + w * 0.5, 59], [cx - 2 + w * 0.5, 57]], deep))
    if (!back) { swordArm(); shieldArm() }
    before(p, q => {
      for (let i = 0; i < 9; i++) { const a = -2.9 + i * 0.37 + (i > 4 ? 0.3 : 0), r = 15 + (i % 2) * 2; limb(q, [[hx + e * Math.cos(a) * 7, hy + Math.sin(a) * 7], [hx + e * (Math.cos(a) * r + 1 + w * 0.4), hy + Math.sin(a) * r * 0.86]], 5, i % 2 ? lock : mane, 1.4) }
      for (const k of [-1, 1]) for (let i = 0; i < 3; i++) limb(q, [[hx + k * 7, hy + 2 + i * 3], [hx + k * (14 - i * 2) + w * 0.4, hy + 7 + i * 4]], 5, i % 2 ? mane : lock, 1.6)
      q.ellipse(hx, hy + 1, 12, 12, ball(mane, hx, hy + 1, 12, 12)); q.poly([[hx - 8, hy + 7], [hx + 8, hy + 7], [hx + 4, hy + 13], [hx + w * 0.3, hy + (back ? 18 : 16)], [hx - 4, hy + 13]], back ? mane : cream)
    })
    if (back) { for (let i = 0; i < 8; i++) { const x = hx - 9 + i * 2.6; p.line(x, hy - 5 + (i % 3) * 3, x + (i - 3.5) * 0.3, hy + 6 + (i % 2) * 5, i % 2 ? lock : cream) } }
    else {
      for (const k of [-3, 1, 4]) p.line(hx + k, hy + 10, hx + k * 0.7, hy + 14, lock)
      before(p, q => { q.ellipse(hx, hy, 8, 8, ball(fur, hx, hy, 9, 9)); q.ellipse(hx, hy + 5, 5, 3.6, cream); q.rect(hx - 2, hy - 4, 4, 7, lit(fur, 1.15)) })
      p.rect(hx - 2, hy + 1, 4, 2, hex('#7a3b34')); p.rect(hx - 0.5, hy + 3, 1, 2, hide); p.rect(hx - 3, hy + 5, 6, 1, hide)
      for (const k of [-1, 1]) { const x = k < 0 ? hx - 6 : hx + 3; p.rect(x, hy - 3, 3, 1, dun); p.rect(x + (k < 0 ? 1 : 0), hy - 2, 2, 2, INK) }
      p.rect(hx - 6, hy + 1, 2, 4, WHITE); p.rect(hx - 4, hy + 1, 1, 1, WHITE)
    }
    // No band goes round: the spikes lie in the mane, and one tall plate stands over the brow.
    before(p, q => { for (const k of [-1, 1]) for (let i = 0; i < 3; i++) limb(q, curve([[hx + k * (4 + i * 2), hy - 9 + i * 2.6], [hx + k * (9 + i), hy - 10 + i * 3.4], [hx + k * (15 - i * 0.5), hy - 15 + i * 5]]), 2.6, i % 2 ? bronze : gold, 1.2) })
    before(p, q => { q.poly([[hx - 4, hy - 8], [hx - 3, hy - 13], [hx, hy - 20], [hx + 3, hy - 13], [hx + 4, hy - 8], [hx, hy - 5]], gold) })
    if (!back) { p.rect(hx - 1, hy - 11, 2, 3, gem); p.line(hx - 1, hy - 15, hx - 1, hy - 12, shine) }
  } },

  /** A merman, blue-gray with red streaks down his chest, a pale bony skull for a face and a great dark fin, red inside, sweeping back from it: a golden two-pronged spear in one hand, a dark trident in the other, and a conch on a string from his arm. */
  kiorasFollower: { w: 92, h: 80, body: 50, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 41 : 46, e = back ? -1 : 1, s = legs(step), d = sink(step), w = [0, 1.6, 0, -1.6][step % 4], X = (u: number) => cx + e * u
    const skin = hex('#7f9dbd'), pale = hex('#c3d3de'), dim = hex('#4d6690'), red = hex('#c93f38'), ember = hex('#f0703c'), navy = hex('#2c2c5c'), scale = hex('#75597a'), plum = hex('#4b3656'), black = hex('#25222c'), gold = hex('#d29a3e'), shine = hex('#f7d98a'), iron = hex('#5d4f5c'), shell = hex('#f3dcbc')
    const mail: Fill = (x, y) => ((y + (x % 6 < 3 ? 0 : 1)) % 4 === 0 ? plum : (x + y) % 5 ? scale : lit(scale, 1.25))
    const pole = (q: Pixels, a: Pt, b: Pt, two: boolean) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n, P = (along: number, across: number): Pt => [b[0] + u * along - v * across, b[1] + v * along + u * across], f = two ? gold : iron, h = two ? shine : hex('#a08a94')
      bar(q, a, P(0, 0), 2.2, (x, y) => ((x + y * 2) % 9 < 2 ? h : f)); bar(q, P(-3, 0), P(1, 0), 4, f)
      for (const k of [-1, 1]) { limb(q, curve([P(0, 0), P(2, 4 * k), P(6, 5 * k), P(14, 3.6 * k)], 4), 2.8, f, 1.4); q.line(...P(4, 5 * k), ...P(11, 4.4 * k), h); limb(q, [P(5, 5 * k), P(3, 8 * k)], 2, f, 1.2) }
      if (!two) limb(q, [P(0, 0), P(15, 0)], 2.6, f, 1.4)
    }
    const conch = (q: Pixels, x: number, y: number) => { q.poly([[x - 7, y + 2], [x - 4, y - 4], [x + 3, y - 5], [x + 8, y - 1], [x + 5, y + 2], [x + 2, y + 5], [x - 3, y + 5]], shell); q.poly([[x - 6, y + 2], [x - 3, y - 3], [x - 1, y - 3], [x - 2, y + 4]], ember); for (const k of [1, 4]) q.line(x + k, y - 4, x + k - 1, y + 3, lit(shell, 0.74)) }
    const fist = (q: Pixels, [x, y]: Pt) => { q.ellipse(x, y, 3, 3, navy); q.rect(x - 1, y - 2, 2, 1, dim) }
    const arm = (q: Pixels, at: Pt[], f: RGB) => { limb(q, at, 6.6, f, 4.6); const [a, b] = [at[1], at[at.length - 1]]; q.poly([[a[0], a[1] + 1], [(a[0] + b[0]) / 2, a[1] + 8], [b[0], b[1] + 1]], red); bar(q, a, b, 4.4, f); bar(q, [(at[0][0] * 2 + a[0]) / 3, (at[0][1] * 2 + a[1]) / 3], [(at[0][0] + a[0]) / 2, (at[0][1] + a[1]) / 2], 6.8, black) }
    const leg = (q: Pixels, at: Pt[], f: RGB, k: number) => { limb(q, at, 7.4, f, 4.6); const [x, y] = at[2]; q.line(at[1][0], at[1][1] - 4, at[1][0], at[1][1] + 4, red, 2); q.poly([[x - 3, y - 2], [x + 3, y - 2], [x + 5 + k * 3, y + 4], [x - 5 + k * 2, y + 4]], dim); for (const u of [-2, 1]) q.line(x + u + k, y + 1, x + u + k * 2, y + 3, navy) }
    // The fin, rib by rib: the skin between is red on the inside and night blue at the edge.
    const fin = (q: Pixels, root: Pt, tips: Pt[], inside: boolean) => {
      const rim: Pt[] = [root]; tips.forEach((t, i) => { rim.push(t); const n = tips[i + 1]; if (n) rim.push([(t[0] + n[0]) * 0.44 + root[0] * 0.12, (t[1] + n[1]) * 0.44 + root[1] * 0.12]) })
      q.poly(rim, navy)
      if (inside) q.poly(rim.map(([x, y]) => [root[0] + (x - root[0]) * 0.78, root[1] + (y - root[1]) * 0.78] as Pt), (x, y) => ((x + y * 2) % 7 < 2 ? hex('#8c2c40') : red))
      for (const t of tips) q.line(root[0], root[1], t[0] * 0.95 + root[0] * 0.05, t[1] * 0.95 + root[1] * 0.05, inside ? hex('#5e2244') : hex('#4f539a'))
    }
    if (side) {
      const hx = cx + 4, hy = 23 + d
      fin(p, [hx - 2, hy + 3], [[hx - 29, hy - 12 + w], [hx - 25, hy + 1 + w], [hx - 27 - w, hy + 17], [hx - 20 - w, hy + 33], [hx - 8, hy + 22]], true)
      before(p, q => pole(q, [cx + 32, 75], [cx + 39, 26 + s], false)); before(p, q => { limb(q, [[cx + 1, 36 + d], [cx + 14, 38 + d], [cx + 35, 43 + d + s]], 5.6, dim, 4.4); fist(q, [cx + 36, 43 + d + s]) })
      leg(p, [[cx - 1, 54 + d], [cx + 1 - s * 4, 62 + d], [cx - 1 - s * 6, 73 - (s < 0 ? 1 : 0)]], dim, 1)
      before(p, q => leg(q, [[cx - 1, 54 + d], [cx + 2 + s * 4, 62 + d], [cx - 1 + s * 6, 73 - (s > 0 ? 1 : 0)]], skin, 1))
      before(p, q => { q.poly([[cx - 6, 33 + d], [cx + 5, 33 + d], [cx + 8, 39 + d], [cx + 5, 47 + d], [cx - 5, 47 + d]], slab(skin, cx - 6, 13)); q.line(cx + 5, 35 + d, cx + 5, 42 + d, red, 2) })
      before(p, q => { q.poly([[cx - 6, 45 + d], [cx + 6, 44 + d], [cx + 6, 54 + d], [cx + 7, 60 + d], [cx - 6, 60 + d]], mail) })
      before(p, q => { q.poly([[cx - 6, 52 + d], [cx + 6, 50 + d], [cx + 6, 54 + d], [cx - 6, 56 + d]], black); limb(q, [[cx - 4, 55 + d], [cx - 8 - w, 64]], 3, black, 2) })
      before(p, q => { q.poly([[hx - 6, hy - 6], [hx - 1, hy - 10], [hx + 5, hy - 8], [hx + 7, hy - 2], [hx + 11, hy + 2], [hx + 8, hy + 4], [hx + 8, hy + 8], [hx + 1, hy + 9], [hx - 3, hy + 11], [hx - 6, hy + 4]], ball(pale, hx, hy, 9, 10)) })
      for (let i = 0; i < 3; i++) p.line(hx - 5, hy - 5 + i * 3, hx + 3, hy - 7 + i * 3, dim)
      p.poly([[hx - 6, hy + 2], [hx - 1, hy + 3], [hx - 3, hy + 10], [hx - 7, hy + 7]], ember); p.rect(hx + 5, hy - 1, 3, 2, INK); p.rect(hx + 6, hy - 1, 1, 1, ember); p.rect(hx + 5, hy + 5, 4, 1, hex('#8c2c40')); p.line(hx + 2, hy + 2, hx + 4, hy + 8, dim); p.poly([[hx + 4, hy + 8], [hx + 8, hy + 8], [hx + 7, hy + 12]], red)
      const hand: Pt = [cx + 23, 43 + d - s]
      before(p, q => pole(q, [cx + 20, 76], [cx + 25, 23 - s], true))
      before(p, q => { arm(q, [[cx - 1, 37 + d], [cx + 9, 45 + d], hand], skin); fist(q, hand) })
      before(p, q => { for (let i = 0; i < 3; i++) limb(q, [[cx - 4 + i * 3, 35 + d], [cx - 7 + i * 3, 29 + d]], 2.6, navy, 1) })
      return
    }
    const hx = cx, hy = 23 + d
    const sail = (q: Pixels) => fin(q, [hx, hy + 2], [[X(-23), hy - 15 + w], [X(-21), hy - 1 + w], [X(-23), hy + 15], [X(-20 - w), hy + 37], [X(-5), hy + 30], [X(8), hy + 26], [X(12), hy + 8]], !back)
    if (!back) sail(p)
    const gear = () => {
      const a: Pt = [X(-26), 42 + d - s], b: Pt = [X(25), 42 + d + s]
      before(p, q => { pole(q, [X(-22), 76], [X(-31), 23 - s], true); pole(q, [X(28), 76], [X(23), 24 + s], false) })
      before(p, q => { arm(q, [[X(-9), 37 + d], [X(-16), 44 + d], a], skin); arm(q, [[X(9), 37 + d], [X(16), 44 + d], b], back ? skin : lit(skin, 0.86)) })
      before(p, q => { fist(q, a); fist(q, b) })
      p.line(X(13), 44 + d, X(13) + w * 0.4, 50 + d, black); before(p, q => conch(q, X(14) + w * 0.6, 55 + d))
    }
    if (back) gear()
    for (const k of [-1, 1]) { const up = k * s > 0 ? 2 : 0; before(p, q => leg(q, [[cx + k * 4, 54 + d], [cx + k * 6, 63 + d], [cx + k * 6, 73 - up]], k < 0 ? skin : lit(skin, 0.82), 0)) }
    before(p, q => { q.poly([[cx - 11, 35 + d], [cx - 6, 32 + d], [cx + 6, 32 + d], [cx + 11, 35 + d], [cx + 9, 42 + d], [cx + 6, 48 + d], [cx - 6, 48 + d], [cx - 9, 42 + d]], slab(skin, cx - 11, 22)) })
    if (!back) { for (const k of [-1, 1]) { p.line(cx + k * 8, 35 + d, cx + k * 4, 38 + d, red, 2); p.line(cx + k * 4, 38 + d, cx + k * 4, 43 + d, red, 2); p.line(cx + k * 8, 38 + d, cx + k * 7, 42 + d, ember) } p.rect(cx - 0.5, 36 + d, 1, 9, dim) }
    before(p, q => q.poly([[cx - 7, 46 + d], [cx, 44 + d], [cx + 7, 46 + d], [cx + 8, 60 + d], [cx, 63 + d], [cx - 8, 60 + d]], mail))
    before(p, q => { q.poly([[cx - 8, 51 + d], [cx + 8, 53 + d], [cx + 8, 57 + d], [cx - 8, 55 + d]], black); limb(q, [[X(4), 56 + d], [X(6) + w, 67]], 3.4, black, 2) })
    before(p, q => { for (const k of [-1, 1]) for (let i = 0; i < 4; i++) limb(q, [[cx + k * (6 + i * 1.8), 35 + d + i * 0.6], [cx + k * (7 + i * 2.8), 29 + d + i * 1.4]], 2.6, navy, 1) })
    if (back) before(p, sail); else gear()
    before(p, q => {
      for (const k of [-1, 1]) q.poly([[hx + k * 6, hy + 1], [hx + k * 11, hy - 2], [hx + k * 9, hy + 5], [hx + k * 10, hy + 10], [hx + k * 4, hy + 8]], ember)
      q.poly([[hx - 3, hy - 11], [hx + 3, hy - 11], [hx + 7, hy - 6], [hx + 8, hy], [hx + 6, hy + 6], [hx + 2, hy + 10], [hx - 2, hy + 10], [hx - 6, hy + 6], [hx - 8, hy], [hx - 7, hy - 6]], ball(pale, hx, hy, 9, 11))
    })
    if (back) { for (const k of [-4, 0, 3]) p.line(hx + k, hy - 8, hx + k, hy + 7, dim); return }
    for (const k of [-1, 1]) { p.line(hx + k * 2, hy - 9, hx + k * 5, hy - 4, dim); p.line(hx + k * 5, hy + 3, hx + k * 3, hy + 7, dim) }
    p.rect(hx - 1, hy - 9, 1, 8, lit(pale, 1.5)); p.rect(hx - 6, hy - 3, 4, 1, dim); p.rect(hx + 2, hy - 3, 4, 1, dim); p.rect(hx - 5, hy - 2, 3, 2, INK); p.rect(hx + 2, hy - 2, 3, 2, INK); p.set(hx - 4, hy - 2, ember); p.set(hx + 3, hy - 2, ember); p.rect(hx - 1, hy + 2, 1, 1, dim); p.rect(hx + 1, hy + 2, 1, 1, dim); p.rect(hx - 3, hy + 5, 6, 1, hex('#8c2c40')); p.poly([[hx - 2, hy + 8], [hx + 2, hy + 8], [hx, hy + 13]], red)
  } },

  /** A seer in a slate-blue hood edged with gold over a long black robe, dark red to the elbows: one hand spread over a black orb in its crown of golden thorns, the other holding up a long needle. */
  painSeer: { w: 92, h: 76, body: 52, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 36 : 46, e = back ? -1 : 1, s = legs(step), d = sink(step), w = [0, 1.4, 0, -1.4][step % 4], X = (u: number) => cx + e * u, bob = [0, -1, -2, -1][step % 4]
    const slate = hex('#66768f'), pale = hex('#8f9db4'), dusk = hex('#414d66'), gold = hex('#d6a24a'), black = hex('#2c2936'), fold = hex('#454054'), skin = hex('#9a9068'), red = hex('#96242c'), vein = hex('#e0524a'), dark = hex('#58141f')
    const raw: Fill = (x, y) => ((x * 2 + y * 3) % 8 < 2 ? vein : (x + y * 3) % 7 < 2 ? dark : red)
    const orbAt = (q: Pixels, x: number, y: number) => {
      for (let i = -3; i <= 3; i++) q.poly([[x + i * 1.6 - 1.5, y + 10], [x + i * 2.7, y + 2 + Math.abs(i % 2) * 2], [x + i * 1.6 + 1.5, y + 10]], i % 2 ? gold : lit(gold, 0.75))
      q.poly([[x - 7, y + 8], [x + 7, y + 8], [x + 4, y + 12], [x - 4, y + 12]], lit(gold, 0.85)); q.rect(x - 2, y + 8, 2, 2, hex('#ffe9a0'))
      q.ellipse(x, y, 6, 6, (_, b) => (b > y + 2 ? hex('#4a1420') : hex('#1b1018'))); q.rect(x + 1, y - 3, 3, 2, hex('#d8343c')); q.rect(x + 2, y - 3, 1, 1, hex('#ffb0a0'))
    }
    const spread = (q: Pixels, [x, y]: Pt, k: number) => { q.ellipse(x, y, 3, 2.8, red); for (let i = 0; i < 4; i++) limb(q, [[x + k, y - 1 + i * 0.8], [x + k * (8.5 - Math.abs(i - 1) * 1.2), y - 3.4 + i * 2.5 + (i % 2 ? w * 0.4 : 0)]], 2, i % 2 ? red : dark, 1.3); limb(q, [[x - k, y + 1], [x + k * 1.5, y + 6]], 2, red, 1.3) }
    const needle = (q: Pixels, [x, y]: Pt, k: number) => { q.line(x, y, x + k * 8, y - 15, hex('#f2d88a')); q.rect(x + k * 8 - 1, y - 16, 2, 2, hex('#fff0b0')) }
    const grip = (q: Pixels, [x, y]: Pt) => { q.ellipse(x, y, 3.2, 3, red); q.rect(x - 2, y - 1, 4, 1, dark); q.rect(x - 2, y + 1, 4, 1, vein) }
    const ribbon = (q: Pixels, at: Pt[], wide: number) => { const c = curve(at); limb(q, c, wide, slate, wide * 0.7); c.forEach(([x, y]) => q.set(x + wide * 0.32, y + wide * 0.3, gold)) }
    const robe = (q: Pixels, l: number, r: number, hl: number, hr: number, top: number) => {
      q.poly([[l, top], [r, top], [r + 1, 52], [hr + w, 73], [hl + w, 73], [l - 1, 52]], black)
      for (let i = 1; i < 5; i++) q.line(l + ((r - l) * i) / 5, 44 + d + i % 2 * 5, hl + ((hr - hl) * i) / 5 + w, 72, i % 2 ? fold : hex('#1d1a26'))
    }
    if (side) {
      const hx = cx + 1, hy = 21 + d, hand: Pt = [cx + 16, 29 + d - s], palm: Pt = [cx + 26, 38 + d + s * 0.6]
      // The empty sleeve that hangs down behind.
      p.poly(curve([[cx - 5, 36 + d], [cx - 10, 46], [cx - 15 - w, 60], [cx - 19 - w, 73], [cx - 14 - w, 73], [cx - 8, 62], [cx - 3, 50]]), black); p.line(cx - 8, 44 + d, cx - 16 - w, 70, fold)
      for (const k of [-1, 1]) p.rect(cx - 1 + k * s * 5, 71 - (k * s > 0 ? 1 : 0), 7, 3, skin)
      before(p, q => robe(q, cx - 7, cx + 6, cx - 11, cx + 10, 35 + d))
      before(p, q => needle(q, hand, 1)); before(p, q => { limb(q, [[cx + 3, 35 + d], [cx + 10, 36 + d], hand], 5, raw, 4); grip(q, hand) })
      before(p, q => orbAt(q, cx + 30, 51 + bob))
      before(p, q => ribbon(q, [[cx + 18, 39 + d], [cx + 17 - w, 48], [cx + 10, 55], [cx + 4, 56]], 3.6))
      before(p, q => { limb(q, [[cx, 38 + d], [cx + 9, 41 + d]], 7.4, skin, 6.4); limb(q, [[cx + 10, 41 + d], palm], 6, raw, 4); spread(q, palm, 1) })
      before(p, q => { bar(q, [cx + 18, 36 + d], [cx + 18, 43 + d], 3, slate); ribbon(q, [[cx + 7, 37 + d], [cx + 8, 44 + d], [cx + 9 - w, 54]], 4) })
      // Cowl over the shoulders, then the hood.
      before(p, q => { q.poly([[cx - 8, 29 + d], [cx + 6, 29 + d], [cx + 10, 34 + d], [cx + 8, 39 + d], [cx, 41 + d], [cx - 9, 42 + d], [cx - 10, 36 + d]], slab(slate, cx - 10, 20)); q.line(cx - 9, 41 + d, cx, 40 + d, gold); q.line(cx, 40 + d, cx + 8, 38 + d, gold); q.line(cx - 7, 35 + d, cx + 8, 33 + d, gold) })
      before(p, q => {
        q.poly([[hx - 11, hy + 10], [hx - 10, hy - 2], [hx - 6, hy - 9], [hx + 1, hy - 13], [hx + 9, hy - 11], [hx + 12, hy - 6], [hx + 8, hy + 2], [hx + 6, hy + 10], [hx - 2, hy + 13]], (x, y) => (x < hx - 6 ? dusk : (x - y * 0.4 + 99) % 8 < 2 ? dusk : y < hy - 7 ? pale : slate))
        q.poly([[hx + 4, hy - 5], [hx + 11, hy - 6], [hx + 10, hy + 1], [hx + 8, hy + 8], [hx + 4, hy + 8]], INK)
        q.poly([[hx + 7, hy - 3], [hx + 10, hy - 3], [hx + 12, hy + 1], [hx + 10, hy + 2], [hx + 10, hy + 6], [hx + 6, hy + 7]], skin); q.rect(hx + 8, hy - 2, 2, 2, INK); q.rect(hx + 9, hy - 2, 1, 1, WHITE); q.rect(hx + 9, hy + 3, 2, 1, red)
        for (const [a, b] of [[[hx + 1, hy - 13], [hx + 11, hy - 7]], [[hx + 7, hy - 8], [hx + 3, hy - 2]], [[hx + 3, hy - 2], [hx + 5, hy + 10]]] as [Pt, Pt][]) q.line(a[0], a[1], b[0], b[1], gold)
      })
      return
    }
    const hx = cx, hy = 21 + d, palm: Pt = [X(-22), 38 + d + s * 0.6], hand: Pt = [X(17), 30 + d - s]
    const arms = () => {
      before(p, q => orbAt(q, X(-27), 51 + bob)); before(p, q => needle(q, hand, e))
      before(p, q => { limb(q, [[X(8), 37 + d], [X(15), 39 + d], hand], 5.6, raw, 4.2); grip(q, hand) })
      before(p, q => ribbon(q, [[X(-16), 39 + d], [X(-15) + w, 48], [X(-11), 55], [X(-7), 58]], 3.6))
      before(p, q => { limb(q, [[X(-7), 37 + d], [X(-12), 40 + d]], 7, skin, 6); limb(q, [[X(-12), 40 + d], palm], 5.8, raw, 4); spread(q, palm, -e) })
      before(p, q => bar(q, [X(-16), 36 + d], [X(-16), 43 + d], 3, slate))
    }
    if (back) arms()
    for (const k of [-1, 1]) p.rect(cx + (k < 0 ? -7 : 2), 71 - (k * s > 0 ? 1 : 0), 5, 3, skin)
    before(p, q => robe(q, cx - 8, cx + 8, cx - 12, cx + 12, 36 + d))
    if (!back) arms()
    before(p, q => ribbon(q, [[X(-8), 38 + d], [X(-8), 46 + d], [X(-7) + w, 55]], 4))
    before(p, q => { q.poly([[cx - 7, 29 + d], [cx + 7, 29 + d], [cx + 12, 36 + d], [cx + 9, 41 + d], [cx, 44 + d], [cx - 9, 41 + d], [cx - 12, 36 + d]], slab(slate, cx - 12, 24)); for (const k of [-1, 1]) q.line(cx + k * 10, 40 + d, cx, 43 + d, gold); q.line(X(-10), 34 + d, X(7), 38 + d, gold) })
    before(p, q => q.poly([[hx - 9, hy + 10], [hx - 11, hy], [hx - 8, hy - 8], [hx - 2, hy - 13], [hx + 2, hy - 13], [hx + 8, hy - 8], [hx + 11, hy], [hx + 9, hy + 10], [hx, hy + 14]], (x, y) => (x > hx + 6 ? dusk : x < hx - 5 || y < hy - 9 ? pale : back && (x - hx + 60) % 5 === 0 && y > hy - 6 ? dusk : slate)))
    if (back) { p.line(X(-9), hy + 8, X(3), hy + 12, gold); p.line(hx, hy - 12, hx, hy - 4, dusk); return }
    p.ellipse(hx, hy + 1, 8, 10, gold); p.ellipse(hx, hy + 1, 6.9, 8.9, INK)
    p.poly([[hx - 5, hy - 2], [hx + 5, hy - 2], [hx + 5, hy + 5], [hx + 2, hy + 9], [hx - 2, hy + 9], [hx - 5, hy + 5]], skin); p.rect(hx + 2, hy - 2, 3, 8, lit(skin, 0.72)); p.rect(hx - 5, hy - 3, 10, 2, hex('#4c4838'))
    p.rect(hx - 4, hy, 3, 2, INK); p.rect(hx + 1, hy, 3, 2, INK); p.set(hx - 3, hy, WHITE); p.set(hx + 2, hy, WHITE); p.rect(hx - 1, hy + 1, 2, 3, lit(skin, 1.18)); p.rect(hx - 2, hy + 6, 4, 1, red)
  } },

  /** A centaur, chestnut with a black tail, and a sunlit forest where the shade of her belly should be: brown arms in bronze, a black crest of braids on a shaven head, and a long bound staff held behind her back. */
  courserOfKruphix: { w: 100, h: 82, body: 49, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 64 : 50, e = back ? -1 : 1, s = legs(step), d = sink(step), w = [0, 1.6, 0, -1.6][step % 4], X = (u: number) => cx + e * u, foot = 79
    const coat = hex('#8e4428'), bay = hex('#5e2a20'), sheen = hex('#b9623a'), skin = hex('#a86c48'), tan = hex('#cf9468'), hair = hex('#2a2026'), strand = hex('#5a4340'), bronze = hex('#c98a3c'), shine = hex('#f6cf7c'), hide = hex('#5a3336'), wood = hex('#6b4c3a'), bind = hex('#a98a62')
    // Trees, with the light falling between them.
    const wood1 = (x: number, y: number): RGB => { const t = Math.sin(x * 0.62 + Math.sin(y * 0.5)) + Math.sin(y * 0.55 + x * 0.17), r = speck(x, y); return r > 0.965 && t > -0.3 ? hex('#fff3a0') : t > 1.1 ? hex('#b5cf45') : t > 0.45 ? hex('#5f9a36') : t > -0.6 ? hex('#2f6a30') : hex('#173d28') }
    const flank = (edge: (x: number) => number, base: Fill): Fill => (x, y) => { const k = y - edge(x) - Math.sin(x * 1.3) * 1.4 - Math.sin(x * 0.5) * 1.5; return k > 0 ? wood1(x, y) : typeof base === 'function' ? base(x, y) : base }
    const staff = (q: Pixels, a: Pt, b: Pt) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n
      bar(q, a, b, 3, (x, y) => ((Math.floor((x - a[0]) * u + (y - a[1]) * v) + 99) % 4 === 0 ? bind : wood)); limb(q, [[b[0] - u * 7, b[1] - v * 7], b], 5, hex('#3a2c2c'), 6.4); q.ellipse(a[0], a[1], 2.6, 2.6, bronze); q.rect(a[0] - 0.5, a[1] - 0.5, 1, 1, INK)
    }
    const hoof = (q: Pixels, x: number, y: number) => { q.poly([[x - 2.4, y - 4], [x + 2.4, y - 4], [x + 4, y], [x - 3, y]], hair) }
    const shank = (q: Pixels, at: Pt[], f: Fill, wide = 7.4) => { limb(q, at.map(([x, y], i): Pt => (i === at.length - 1 ? [x, y - 4] : [x, y])), wide, f, 3.6); hoof(q, at[at.length - 1][0], at[at.length - 1][1]) }
    const cuff = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, b, 5.4, bronze, 6.4); q.line(a[0] - 1, a[1], b[0] - 2, b[1], shine) }
    if (side) {
      const hx = cx + 2, hy = 18 + d, rump = 30
      staff(p, [cx - 41, 20 + d], [cx + 14, 74 + d])
      const tail = curve([[rump - 6, 47 + d], [rump - 12, 52 + d], [rump - 13 - w, 62], [rump - 15 - w * 2, 74]])
      const legAt = (x: number, k: number, f: Fill, hind: boolean) => (q: Pixels) => shank(q, hind ? [[x, 54 + d], [x + 2 + k * 3, 62 + d], [x - 3 + k * 4, 68], [x - 1 + k * 7, foot - (k > 0 ? 2 : 0)]] : [[x, 54 + d], [x + k * 4, 65], [x + k * (k < 0 ? 8 : 6), foot - (k > 0 ? 2 : 0)]], f, hind ? 10 : 7.4)
      const shade: Fill = (x, y) => (y < 66 ? lit(wood1(x, y), 0.62) : bay)
      legAt(rump + 5, -s, shade, true)(p); legAt(cx + 1, s, shade, false)(p)
      before(p, q => { limb(q, tail, 7, hair, 3); tail.forEach(([x, y], i) => i % 2 && q.line(x - 1, y - 1, x - 1, y + 2, strand)) })
      const under = (x: number) => (x < rump + 3 ? 58 : 50) + d
      before(p, q => {
        legAt(rump, s, flank(() => 62 + d, coat), true)(q); legAt(cx - 3, -s, flank(() => 46 + d, coat), false)(q)
        q.poly(curve([[rump - 8, 54 + d], [rump - 7, 46 + d], [rump, 41 + d], [rump + 13, 43 + d], [cx - 8, 42 + d], [cx, 38 + d], [cx + 6, 44 + d], [cx + 6, 53 + d], [cx - 2, 60 + d], [rump + 15, 61 + d], [rump + 5, 63 + d], [rump - 4, 61 + d], [rump - 8, 54 + d]], 4), flank(under, (x, y) => (y < 46 + d && x < rump + 10 && x > rump - 4 ? sheen : coat)))
        for (const [x, t] of [[rump + 2, 69], [cx - 3, 69]]) for (let u = -9; u < 11; u++) for (let y = t; y < foot - 4; y++) if (q.solid(x + u, y)) q.set(x + u, y, (x + u + y) % 9 ? coat : sheen)
      })
      // The far arm goes back to the staff; the near one hangs.
      before(p, q => { limb(q, [[cx - 3, 30 + d], [cx - 13, 35 + d], [cx - 19, 42 + d]], 5, lit(skin, 0.82), 4); cuff(q, [cx - 18, 41 + d], [cx - 13, 34 + d]); q.ellipse(cx - 20, 42.5 + d, 2.8, 2.6, lit(skin, 0.82)) })
      before(p, q => { q.poly([[cx - 5, 27 + d], [cx + 4, 26 + d], [cx + 8, 32 + d], [cx + 5, 38 + d], [cx + 6, 45 + d], [cx - 6, 45 + d], [cx - 5, 36 + d]], slab(hide, cx - 6, 14)); q.line(cx - 4, 27 + d, cx + 5, 37 + d, bronze); q.poly([[cx - 6, 39 + d], [cx + 6, 39 + d], [cx + 8, 47 + d], [cx, 46 + d], [cx - 8, 46 + d]], slab(bronze, cx - 7, 15)); q.line(cx - 6, 41 + d, cx + 5, 41 + d, shine) })
      before(p, q => { limb(q, [[cx, 30 + d], [cx + 1, 38 + d], [cx + 3 + s, 46 + d]], 6, skin, 4.4); for (const y of [34, 36]) q.rect(cx - 2, y + d, 6, 1, hide); cuff(q, [cx + 3 + s, 47 + d], [cx + 1, 39 + d]); limb(q, [[cx + 3 + s, 49 + d], [cx + 4 + s, 52 + d]], 4, skin, 3) })
      before(p, q => { q.ellipse(cx, 29 + d, 4.4, 3.6, tan) })
      before(p, q => {
        for (let i = 0; i < 4; i++) limb(q, curve([[hx - 3 - i, hy - 5 + i], [hx - 9, hy + 2 + i], [hx - 10 + i * 1.6 - w * 0.6, hy + 14 + i]]), 3, i % 2 ? strand : hair, 1.8)
        q.rect(hx - 4, hy + 5, 6, 8, lit(skin, 0.85)); q.poly([[hx - 6, hy - 5], [hx, hy - 9], [hx + 6, hy - 7], [hx + 7, hy - 2], [hx + 9, hy + 1], [hx + 7, hy + 3], [hx + 7, hy + 7], [hx + 3, hy + 9], [hx - 3, hy + 6], [hx - 6, hy + 2]], ball(skin, hx + 1, hy, 9, 9))
        q.poly([[hx - 8, hy + 3], [hx - 9, hy - 5], [hx - 5, hy - 10], [hx + 1, hy - 12], [hx + 6, hy - 10], [hx + 7, hy - 7], [hx + 1, hy - 8], [hx - 4, hy - 5], [hx - 5, hy + 3]], hair); q.line(hx - 6, hy - 7, hx - 1, hy - 10, strand); q.line(hx - 7, hy - 4, hx - 7, hy + 2, strand)
      })
      before(p, q => q.poly([[hx - 1, hy + 4], [hx - 5, hy - 4], [hx + 2, hy], [hx + 1, hy + 3]], tan)); p.rect(hx + 4, hy - 3, 3, 1, hair); p.rect(hx + 5, hy - 1, 2, 2, INK); p.rect(hx + 5, hy + 5, 3, 1, hex('#7b3436')); p.line(hx - 3, hy - 4, hx + 2, hy - 5, lit(skin, 0.7))
      return
    }
    const hx = cx, hy = 17 + d
    if (!back) staff(p, [X(23), 15 + d], [X(-17), 73 + d])
    const tors = (q: Pixels) => { q.poly([[cx - 8, 28 + d], [cx + 8, 28 + d], [cx + 7, 35 + d], [cx + 5, 40 + d], [cx + 6, 47 + d], [cx - 6, 47 + d], [cx - 5, 40 + d], [cx - 7, 35 + d]], slab(hide, cx - 8, 16)); q.poly([[cx - 6, 40 + d], [cx + 6, 40 + d], [cx + 8, 47 + d], [cx, 50 + d], [cx - 8, 47 + d]], slab(bronze, cx - 8, 16)); q.line(cx - 5, 42 + d, cx + 5, 42 + d, shine); q.line(X(-6), 28 + d, X(5), 38 + d, bronze) }
    const body = (q: Pixels) => {
      const top = back ? 44 : 43, edge = () => (back ? 59 : 55) + d
      for (const k of [-1, 1]) { const up = k * s > 0 ? 3 : 0, x = cx + k * 6; shank(q, [[x, 55 + d], [x + k, 66 - up * 0.5], [x, foot - up]], (u, y) => (y < 67 && !back ? wood1(u, y) : y > 67 ? coat : flank(edge, coat) instanceof Function ? (flank(edge, coat) as (x: number, y: number) => RGB)(u, y) : coat), 8.6) }
      q.ellipse(cx, 54 + d, back ? 13 : 11, 54 - top, flank(edge, ball(coat, cx, 54 + d, 12, 12)))
      if (!back) q.poly([[cx - 7, 42 + d], [cx + 7, 42 + d], [cx + 10, 52 + d], [cx - 10, 52 + d]], coat)
    }
    const hindLegs = () => { for (const k of [-1, 1]) { const up = k * s < 0 ? 3 : 0; shank(p, [[cx + k * 9, 56 + d], [cx + k * 11, 66], [cx + k * 10, foot - 2 - up]], bay, 6) } }
    const nearArm = () => before(p, q => { limb(q, [[X(-9), 31 + d], [X(-12), 39 + d], [X(-11), 47 + d + s]], 5.6, skin, 4.2); q.rect(X(-11) - 3, 35 + d, 6, 1, hide); cuff(q, [X(-11.5), 47 + d + s], [X(-12), 40 + d]); limb(q, [[X(-11), 49 + d + s], [X(-11), 52 + d + s]], 4, skin, 3) })
    const farArm = () => before(p, q => { limb(q, [[X(9), 31 + d], [X(14), 37 + d], back ? [X(6), 41 + d] : [X(11), 44 + d]], 5.6, lit(skin, 0.9), 4.2); cuff(q, back ? [X(8), 40 + d] : [X(12), 43 + d], [X(14), 37 + d]); if (back) q.ellipse(X(5), 41 + d, 2.8, 2.6, skin) })
    const head = () => {
      before(p, q => {
        q.rect(hx - 3, hy + 6, 6, 6, lit(skin, 0.8)); for (const k of [-1, 1]) q.ellipse(cx + k * 8, 30 + d, 4, 3.4, tan)
        if (!back) limb(q, curve([[X(4), hy + 2], [X(8), hy + 7], [X(7) + w * 0.6, hy + 16]]), 3.4, hair, 2)
        q.ellipse(hx, hy, 7.4, 8.6, ball(skin, hx, hy, 8, 9)); for (const k of [-1, 1]) q.poly([[hx + k * 6, hy + 3], [hx + k * 11, hy - 3], [hx + k * 6, hy - 2]], tan)
        q.poly([[hx - 4, hy - 5], [hx - 4, hy - 10], [hx, hy - 12], [hx + 4, hy - 10], [hx + 4, hy - 5], [hx, hy - 3]], hair); q.line(hx - 2, hy - 10, hx - 2, hy - 5, strand); q.line(hx + 2, hy - 10, hx + 2, hy - 5, strand)
        if (back) for (let i = -2; i <= 2; i++) limb(q, curve([[hx + i * 1.4, hy - 6], [hx + i * 2, hy + 4], [hx + i * 2.2 + w * 0.6, hy + 15 - Math.abs(i)]]), 3, i % 2 ? strand : hair, 1.8)
      })
      if (back) return
      for (const k of [-1, 1]) p.line(hx + k * 5, hy - 5, hx + k * 6, hy - 3, lit(skin, 0.7))
      p.rect(hx - 5, hy - 2, 3, 1, hair); p.rect(hx + 2, hy - 2, 3, 1, hair); p.rect(hx - 4, hy, 2, 2, INK); p.rect(hx + 2, hy, 2, 2, INK); p.rect(hx - 1, hy + 1, 2, 2, tan); p.rect(hx - 2, hy + 5, 4, 1, hex('#7b3436'))
    }
    hindLegs()
    if (!back) { before(p, body); farArm(); before(p, tors); nearArm(); head(); return }
    nearArm(); before(p, tors); head(); before(p, q => staff(q, [X(23), 15 + d], [X(-15), 68 + d])); farArm(); before(p, body); p.ellipse(cx - 3, 49 + d, 4, 2, sheen)
    before(p, q => { limb(q, curve([[cx, 48 + d], [cx + w * 0.5, 58 + d], [cx + w * 1.6, 74]]), 6, hair, 3); q.line(cx - 1, 50 + d, cx - 1 + w, 68, strand) })
  } },

  /** The god of revels: red hair and beard, burning eyes and twisted golden horns in a cloud of night, a body that fades into stars, green ribbons about him and a bonfire at his feet: a bronze bowl that steams with sky in one hand, a lantern staff with two long points in the other. */
  xenagos: { w: 124, h: 108, body: 45, glow: 0.18, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 46 : 62, e = back ? -1 : 1, d = [0, 1, 1, 0][step % 4], w = [0, 2, 0, -2][step % 4], X = (u: number) => cx + e * u
    const sky = nyx(step), skin = hex('#d08a4c'), glow = hex('#f6c878'), ruddy = hex('#a33a2a'), hair = hex('#a32b26'), flame = hex('#dd5a36'), wine = hex('#5e1a26'), horn = hex('#c0913f'), pale = hex('#f0cf86'), green = hex('#3c8a68'), leaf = hex('#74c298'), fern = hex('#215442'), bronze = hex('#94763a'), gleam = hex('#e6cb78'), iron = hex('#4a4a62'), edge = hex('#7c7f9c'), dusk = hex('#4c3550')
    const teal = hex('#2f8f8c'), violet = hex('#7c55b4'), rim: Fill = (x, y) => (Math.sin(x * 0.3) + Math.sin(y * 0.37) > 0.3 ? hex('#3d3484') : hex('#1f6272'))
    const puff = (q: Pixels, at: [number, number, number][]) => { for (const [x, y, r] of at) q.ellipse(x, y, r, r, rim); for (const [x, y, r] of at) q.ellipse(x, y, r - 1.7, r - 1.7, sky) }
    // Silk that turns over as it blows: narrow at each turn, and darker on its other side.
    const ribbon = (q: Pixels, at: Pt[], wide = 6) => { const c = curve(at, 8), n = c.length - 1, turn = (i: number) => Math.cos((i / n) * 7.5); c.forEach((a, i) => { if (i) bar(q, c[i - 1], a, 2 + (wide - 2) * Math.abs(turn(i - 1)), turn(i) < 0 ? fern : green, 2 + (wide - 2) * Math.abs(turn(i))) }); c.forEach(([x, y], i) => { if (turn(i) > 0.35) q.set(x, y - turn(i) * wide * 0.36, leaf) }) }
    const horns = (q: Pixels, x: number, y: number, ks: number[]) => { for (const k of ks) { limb(q, curve([[x + k * 3, y], [x + k * 9, y - 5], [x + k * 13, y - 13], [x + k * 9, y - 18], [x + k * 15, y - 23]]), 4.4, horn, 1.4); limb(q, curve([[x + k * 9, y - 3], [x + k * 17, y - 4], [x + k * 20, y - 10], [x + k * 24, y - 12]]), 3.4, horn, 1.3); limb(q, curve([[x + k * 2, y - 2], [x + k * 4, y - 11], [x + k * 2, y - 18]]), 3, horn, 1.2); q.line(x + k * 9, y - 6, x + k * 12, y - 12, pale); q.line(x + k * 14, y - 4, x + k * 18, y - 6, pale) } }
    const bowl = (q: Pixels, x: number, y: number) => { q.poly([[x - 13, y], [x + 13, y], [x + 10, y + 6], [x + 5, y + 10], [x - 5, y + 10], [x - 10, y + 6]], ball(bronze, x, y + 3, 13, 8)); q.rect(x - 14, y - 2, 28, 3, gleam); q.rect(x - 13, y, 26, 1, lit(bronze, 0.65)); q.rect(x - 5, y + 3, 4, 2, gleam) }
    const steam = (q: Pixels, x: number, y: number, k: number) => { const at: [number, number, number][] = [[-5, -3, 5], [5, -4, 5.4], [0, -9, 6], [-3, -17, 5], [3, -23, 3.8], [0, -29, 2.6]].map(([u, v, r], i) => [x + k * u + Math.sin(i * 1.4 + step * 1.57) * 1.5, y + v, r]); for (const [u, v, r] of at) q.ellipse(u, v, r, r, (a, b) => (Math.sin(a * 0.5) + Math.sin(b * 0.4) > 0.2 ? violet : teal)); for (const [u, v, r] of at) q.ellipse(u + 0.6, v + 0.8, r - 1.6, r - 1.6, sky) }
    const staff = (q: Pixels, a: Pt, b: Pt) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n, P = (along: number, across: number): Pt => [b[0] + u * along - v * across, b[1] + v * along + u * across]
      bar(q, a, b, 3.4, iron); q.line(a[0] - 1, a[1], b[0] - 1, b[1], edge)
      q.poly([P(-3, -4), P(8, -8), P(14, -4), P(14, 4), P(8, 8), P(-3, 4)], iron)
      for (const k of [-1, 1]) { q.poly([P(0, k), P(7, k), P(11, 2.6 * k), P(8, 6 * k), P(1, 3.6 * k)], hex('#ffb070')); q.ellipse(...P(5.5, 3 * k), 1.8, 1.8, WHITE); limb(q, curve([P(13, 3 * k), P(15, 7 * k), P(18, 8 * k)], 3), 2.2, iron, 1.2); limb(q, [P(13, 2.2 * k), P(30, 2.6 * k)], 3, iron, 1.4); q.line(...P(15, 2.4 * k), ...P(27, 2.6 * k), edge) }
    }
    const fist = (q: Pixels, [x, y]: Pt) => { q.ellipse(x, y, 3.8, 3.6, dusk); q.rect(x - 2, y - 2, 4, 1, skin); q.rect(x - 2, y + 1, 4, 1, skin) }
    const pyre = (q: Pixels, x0: number, x1: number, tall: number) => {
      const n = 9; for (const [f, k] of [[hex('#d8431f'), 1], [hex('#ff8a2c'), 0.68], [hex('#ffdc5e'), 0.36]] as [RGB, number][]) for (let i = 0; i < n; i++) { const t = i / (n - 1), x = x0 + (x1 - x0) * t, h = tall * k * (0.5 + 0.5 * Math.sin(t * Math.PI)) * (0.72 + 0.28 * Math.sin(i * 2.3 + step * 1.57)), b = ((x1 - x0) / n) * (0.5 + k * 0.35); q.poly([[x - b, 105], [x - b * 0.7, 105 - h * 0.45], [x + Math.sin(i + step * 1.57) * 1.6, 105 - h], [x + b * 0.7, 105 - h * 0.4], [x + b, 105]], f) }
    }
    // The gown that is no gown: ruddy at the waist, then only sky.
    const gown = (q: Pixels, at: Pt[]) => { q.poly(at, (x, y) => { const c = (sky as (x: number, y: number) => RGB)(x, y), k = (y - 62 - d) / 16 + Math.sin(x * 0.9) * 0.16; return k < 0.25 ? ruddy : k < 0.55 ? ((x + y) % 2 ? ruddy : wine) : k < 0.8 ? ((x + y) % 2 ? wine : c) : c }) }
    if (side) {
      const hx = cx + 4, hy = 34 + d, bx = cx + 45, by = 63 + d + w * 0.5, hand: Pt = [cx + 19, 70 + d]
      puff(p, [[hx - 11, hy - 11, 11], [hx - 18, hy, 11], [hx - 17, hy + 12, 10], [hx - 21, hy + 22, 7], [hx - 2, hy - 14, 9]].map(([x, y, r], i) => [x + Math.sin(i * 2 + step * 1.57), y, r]))
      before(p, q => staff(q, [cx + 14, 96 + d], [cx + 27, 41 + d])); before(p, q => { limb(q, [[cx + 2, 52 + d], [cx + 9, 63 + d], hand], 7, lit(skin, 0.7), 5); bar(q, [cx + 10, 64 + d], hand, 6.6, dusk); fist(q, hand) })
      before(p, q => ribbon(q, [[cx - 4, 50 + d], [cx - 14, 62 + w], [cx - 24, 68 - w], [cx - 33, 79 + w], [cx - 42, 78 - w]]))
      before(p, q => gown(q, [[cx - 6, 60 + d], [cx + 8, 60 + d], [cx + 11, 78], [cx + 19 + w * 0.5, 104], [cx - 24 + w * 0.5, 104], [cx - 12, 78]]))
      before(p, q => { q.poly([[cx - 8, 48 + d], [cx + 5, 46 + d], [cx + 11, 53 + d], [cx + 8, 63 + d], [cx - 6, 64 + d]], slab(skin, cx - 8, 20)); q.poly([[cx - 6, 58 + d], [cx + 9, 57 + d], [cx + 8, 65 + d], [cx - 6, 65 + d]], ruddy); q.line(cx + 2, 56 + d, cx + 9, 55 + d, ruddy) })
      before(p, q => pyre(q, cx - 16, cx + 20, 20))
      before(p, q => horns(q, hx - 3, hy - 7, [-1])); before(p, q => limb(q, curve([[hx + 2, hy - 8], [hx + 7, hy - 14], [hx + 4, hy - 20], [hx + 8, hy - 26]]), 4, horn, 1.4))
      before(p, q => { for (let i = 0; i < 6; i++) limb(q, curve([[hx - 2, hy - 8 + i * 2], [hx - 10, hy + 1 + i * 2], [hx - 9 - i + w * 0.6, hy + 12 + i * 2], [hx - 15 + i * 2 - w, hy + 23 + i]]), 4, [hair, flame, wine][i % 3], 1.8); q.ellipse(hx - 2, hy - 2, 9, 9, hair) })
      before(p, q => { q.poly([[hx, hy - 7], [hx + 6, hy - 7], [hx + 9, hy - 2], [hx + 12, hy + 2], [hx + 9, hy + 4], [hx + 8, hy + 8], [hx, hy + 8]], skin); q.poly([[hx + 4, hy - 7], [hx + 7, hy - 7], [hx + 9, hy - 2], [hx + 5, hy - 2]], glow); q.poly([[hx - 2, hy + 4], [hx + 9, hy + 5], [hx + 10, hy + 10], [hx + 7 + w * 0.4, hy + 16], [hx + 1, hy + 12]], hair); q.line(hx + 4, hy + 7, hx + 6, hy + 13, flame); q.line(hx + 7, hy + 7, hx + 7, hy + 12, flame) })
      p.rect(hx + 4, hy - 3, 5, 1, wine); p.line(hx - 4, hy - 9, hx + 4, hy - 9, flame)
      before(p, q => steam(q, bx + 2, by - 3, 1)); before(p, q => { q.ellipse(bx - 2, by + 10, 5, 3.4, dusk); for (const k of [-4, 0, 4]) limb(q, [[bx + k - 1, by + 10], [bx + k, by + 14]], 2.6, dusk, 2) }); before(p, q => bowl(q, bx, by))
      before(p, q => limb(q, [[cx - 2, 53 + d], [cx + 12, 64 + d], [bx - 7, by + 11]], 8, (x, y) => (x < cx + 7 ? (sky as (x: number, y: number) => RGB)(x, y) : skin), 5.4))
      before(p, q => ribbon(q, [[cx - 7, 50 + d], [cx, 47 + d], [cx + 5, 55 + d], [cx + 2, 66 + d], [cx - 8 - w, 76], [cx - 20, 84 + w], [cx - 30, 92 - w]]))
      return
    }
    const hx = cx, hy = 34 + d, bx = X(-36), by = 57 + d + w * 0.5, hand: Pt = [X(25), 68 + d]
    const cloud: [number, number, number][] = [[-13, -10, 11], [13, -11, 11], [0, -16, 11], [-18, 2, 11], [17, 1, 9], [-21, 13, 10], [18, 11, 7]].map(([u, v, r], i) => [X(u) + Math.sin(i * 2 + step * 1.57), hy + v, r])
    const gear = () => {
      before(p, q => steam(q, bx, by - 3, e))
      if (back) before(p, q => bowl(q, bx, by))
      before(p, q => { limb(q, [[X(-10), 53 + d], [X(-19), 62 + d], [bx + e * 7, by + 10]], 8, (x, y) => (Math.abs(x - cx) < 20 ? (sky as (x: number, y: number) => RGB)(x, y) : skin), 5.4); q.ellipse(bx, by + 10, 6, 3.4, dusk); for (const k of [-4, 0, 4]) limb(q, [[bx + k, by + 10], [bx + k, by + 14]], 2.6, dusk, 2) })
      if (!back) before(p, q => bowl(q, bx, by))
      before(p, q => staff(q, [X(18), 96 + d], [X(36), 42 + d])); before(p, q => { limb(q, [[X(10), 53 + d], [X(17), 63 + d], hand], 7.4, skin, 5); bar(q, [X(17), 63 + d], hand, 6.6, dusk); fist(q, hand) })
    }
    if (!back) { puff(p, cloud); before(p, q => horns(q, hx, hy - 7, [-1, 1])) } else gear()
    before(p, q => { ribbon(q, [[X(9), 50 + d], [X(13), 60 + d], [X(12) + w, 72], [X(20), 82 - w], [X(30) + w, 84]]) })
    before(p, q => gown(q, [[cx - 7, 60 + d], [cx + 7, 60 + d], [cx + 11, 78], [cx + 23 + w * 0.5, 104], [cx - 23 + w * 0.5, 104], [cx - 11, 78]]))
    before(p, q => { q.poly([[cx - 13, 50 + d], [cx - 7, 46 + d], [cx + 7, 46 + d], [cx + 13, 50 + d], [cx + 10, 57 + d], [cx + 7, 65 + d], [cx - 7, 65 + d], [cx - 10, 57 + d]], back ? sky : slab(skin, cx - 13, 26)); if (!back) { q.poly([[cx - 8, 57 + d], [cx + 8, 57 + d], [cx + 7, 65 + d], [cx - 7, 65 + d]], ruddy); q.rect(cx - 0.5, 50 + d, 1, 12, ruddy); q.line(cx - 8, 56 + d, cx - 2, 57 + d, ruddy); q.line(cx + 2, 57 + d, cx + 8, 56 + d, ruddy); q.rect(cx + 3, 51 + d, 4, 2, glow) } })
    before(p, q => pyre(q, cx - 20, cx + 20, back ? 13 : 21))
    if (!back) gear()
    before(p, q => ribbon(q, [[X(-12), 49 + d], [X(-4), 51 + d], [X(-2), 59 + d], [X(-9), 68 + d], [X(-20) + w, 73], [X(-31), 78 + w], [X(-27) - w, 88], [X(-36), 94 - w]]))
    if (back) { before(p, q => puff(q, cloud)); before(p, q => horns(q, hx, hy - 7, [-1, 1])) }
    before(p, q => {
      for (const k of [-1, 1]) for (let i = 0; i < 5; i++) limb(q, curve([[hx + k * 3, hy - 8 + i], [hx + k * (10 - i), hy + 2 + i], [hx + k * (9 - i * 0.6) + w * 0.5, hy + 13 + i], [hx + k * (k === e ? 19 - i * 1.6 : 13 - i) - w, hy + (k === e ? 20 + i * 1.4 : 13 + i)]]), 4, [hair, flame, wine][i % 3], 1.8)
      q.ellipse(hx, hy - 2, 9, 9, hair)
      if (back) for (let i = -2; i <= 2; i++) limb(q, curve([[hx + i * 2, hy - 8], [hx + i * 3, hy + 6], [hx + i * 2.6 + w * 0.5, hy + 24 - Math.abs(i) * 2]]), 4, [flame, hair, wine][(i + 3) % 3], 2)
    })
    if (back) return
    before(p, q => { q.poly([[hx - 5, hy - 7], [hx + 5, hy - 7], [hx + 7, hy], [hx + 5, hy + 8], [hx - 5, hy + 8], [hx - 7, hy]], skin); q.poly([[hx - 4, hy - 7], [hx + 1, hy - 7], [hx, hy - 3], [hx - 5, hy - 3]], glow); q.rect(hx - 1, hy - 3, 2, 6, glow); q.poly([[hx - 7, hy + 2], [hx - 3, hy + 5], [hx + 3, hy + 5], [hx + 7, hy + 2], [hx + 6, hy + 8], [hx + 2 + w * 0.4, hy + 15], [hx - 1 + w * 0.4, hy + 15], [hx - 6, hy + 8]], hair); q.poly([[hx + 4, hy - 1], [hx + 7, hy - 1], [hx + 7, hy + 3], [hx + 3, hy + 4]], ruddy); q.line(hx - 3, hy + 8, hx - 1, hy + 12, flame); q.line(hx + 3, hy + 8, hx + 2, hy + 12, flame); q.rect(hx - 3, hy + 6, 6, 1, wine) })
    p.rect(hx - 6, hy - 3, 5, 3, wine); p.rect(hx + 1, hy - 3, 5, 3, wine)
  }, spark(p, view, step) {
    const d = [0, 1, 1, 0][step % 4], hot = hex('#fff6b8')
    if (view === 'side') { p.rect(55, 32 + d, 3, 2, hot) } else if (view === 'front') { p.rect(57, 32 + d, 3, 2, hot); p.rect(64, 32 + d, 3, 2, hot) }
    const x = view === 'side' ? 46 : 62
    for (let i = 0; i < 7; i++) { const t = (i * 5 + step * 3) % 12; p.set(x - 18 + i * 6 + (t % 3), 90 - t, i % 2 ? hex('#ffb648') : hex('#ff7a30')) }
  } },
} satisfies Record<string, Beast>
