import { type Fill, hex, lit, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, man, orb, sink, slab, WHITE } from './tools.ts'

type Spot = [number, number]
/** A point on a smooth curve through the given ones. */
const along = (pts: Spot[], t: number): Spot => {
  const n = pts.length - 1, i = Math.min(n - 1, Math.floor(t * n)), f = t * n - i, at = (k: number) => pts[Math.max(0, Math.min(n, k))], [a, b, c, d] = [at(i - 1), at(i), at(i + 1), at(i + 2)]
  const one = (k: 0 | 1) => 0.5 * (2 * b[k] + (c[k] - a[k]) * f + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * f * f + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * f * f * f)
  return [one(0), one(1)]
}
/** A curve as thick as `wide` says at each place along it. */
const curve = (p: Pixels, pts: Spot[], wide: (t: number) => number, f: (t: number) => Fill, n = 60) => {
  for (let i = 0; i <= n; i++) { const t = i / n, [x, y] = along(pts, t), r = wide(t); if (r < 1) p.rect(Math.floor(x), Math.floor(y), 1, 1, f(t)); else p.ellipse(x, y, r, r, f(t)) }
}

/** Visions. */
export const VISIONS = {
  /** Wings taller than she is, folded over at the top and hanging to her heels; white hair, a shell of blue steel on one shoulder, a striped gown with a train that never touches the ground, and a needle of a gold sword. */
  archangel: { w: 68, h: 64, body: 33, flies: true, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = step % 4, beat = [0, 3, 1, -2][t], cx = side ? 43 : 34, foot = 58, skin = hex('#8a5236'), white = hex('#fbf6ea'), down = hex('#d9b897'), shade = hex('#b98d72'), blue = hex('#8fa9d6'), steel = hex('#5f7cb4'), pale = hex('#e4ecfa')
    const wing = (x: number, y: number, d: number, f: number, back = 0) => {
      const arm: Spot[] = [[x, y], [x + d * 5, y - 10], [x + d * (10 + back), y - 21 - beat], [x + d * (15 + back), y - 25 - beat]], tip = (u: number): Spot => [x + d * (7 + 18 * u - 3 * u ** 6 + back * 0.6), y - 3 + 21 * u ** 1.4 - beat * 1.3 * u + (u > 0.95 ? 2 : 0)]
      for (let i = 0; i <= 10; i++) {
        const u = i / 10, a = along(arm, 0.15 + u * 0.85), b = tip(u), m: Spot = [(a[0] + b[0]) / 2 + d * (1 + 6 * u), (a[1] + b[1]) / 2 - 3]
        curve(p, [a, m, b], v => 2.1 - v * 1.2, v => lit(i === 10 ? white : v < 0.25 ? down : i % 2 ? white : v > 0.7 ? shade : down, f), 60)
      }
      curve(p, arm, v => 1.6 + v * 1.1, () => lit(white, f)); const [a, b] = along(arm, 1); p.ellipse(a + d * 0.5, b + 1.5, 3, 3, lit(white, f))
    }
    const y = foot - 20, sway = [0, 1, 0, -1][t]
    if (side) { wing(cx - 1, y, -1, 0.8, 5); wing(cx - 3, y + 1, -1, 1) } else if (!back) for (const d of [-1, 1]) wing(cx + d * 3, y, d, d < 0 ? 1 : 0.92)
    // The train goes off to one side, then the gown over it.
    const away = side || back ? -1 : 1
    for (const [u, v, w, f] of [[17, -4, 1.3, pale], [14, 0, 1.7, blue], [9, 2, 2.2, white]] as [number, number, number, RGB][]) curve(p, [[cx, foot - 13], [cx + away * (u * 0.35 + sway), foot - 6 + v * 0.4], [cx + away * (u * 0.7 - sway), foot - 2 + v * 0.7 + sway], [cx + away * (u + sway), foot + v - 1 - sway]], q => w * (1 - q * 0.6), () => f)
    const m = man(p, { cx, foot, view, step: 0, skin, body: white, legs: white, trim: steel, torso: 9, leg: 13, noLegs: true, sleeve: skin, bare: 'both', eye: hex('#e6f4ff') }), { top, hip, hx, hy } = m
    p.poly([[cx - 4, hip - 1], [cx + 4, hip - 1], [cx + 4 + sway, foot + 1], [cx + sway, foot + 3], [cx - 4 + sway, foot + 1]], (a, b) => ((b + Math.abs(a - cx)) % 5 < 2 ? steel : a > cx + 2 ? lit(pale, 0.82) : pale))
    if (!back) { p.rect(side ? cx + 1 : cx - 1, top + 4, 2, 2, steel); if (!side) { p.rect(cx - 2, top, 4, 2, skin) } }
    const hand: Spot = side ? [cx + 5, hip] : back ? [m.l - 3, hip] : [m.r + 2, hip], n = back ? -1 : 1
    const arm = (x: number, y0: number, h: Spot) => { p.line(x, y0, h[0], h[1], skin, 2); p.rect(h[0], h[1] - 2, 2, 2, blue); p.rect(h[0], h[1], 2, 2, lit(skin, 1.15)) }
    // The sword hangs from her hand, point down.
    p.line(hand[0] + 1, hand[1] + 1, hand[0] + 1 + n * 5, foot + 2, GOLD, 1); p.line(hand[0] + 1 + n, hand[1] + 1, hand[0] + 1 + n * 6, foot + 2, hex('#fff0b0'), 1); p.line(hand[0] - 1, hand[1] + 2 + (n < 0 ? 1 : 0), hand[0] + 3, hand[1] + 2 - (n < 0 ? 0 : 1), steel)
    if (side) arm(cx - 1, top + 1, hand)
    else { arm(back ? m.l - 1 : m.r - 1, top + 1, hand); arm(back ? m.r - 1 : m.l - 1, top + 1, back ? [m.r + 2, hip - 1 + sway] : [m.l - 4, hip - 1 + sway]) }
    if (back) for (const d of [1, -1]) wing(cx + d * 3 - 0.5, y, d, d < 0 ? 1 : 0.92)
    const sx = side ? cx - 3 : back ? m.r - 2 : m.l - 3
    p.ellipse(sx + 1.5, top + 2.5, 3.6, 3, blue); for (const i of [0, 2, 4]) p.rect(sx + i, top - 1, 1, 4, steel); p.rect(sx, top - 1, 4, 1, pale)
    // Hair as white as the wings, blowing out behind.
    const cool = hex('#dce9ff'), dim = hex('#a9bfe6')
    p.rect(hx + 1, hy - 2, 6, 1, WHITE); p.rect(hx, hy - 1, 8, 3, cool); p.rect(hx + 6, hy - 1, 2, 3, dim)
    if (back) { p.rect(hx - 1, hy, 10, 12, cool); for (const u of [1, 4, 7]) p.rect(hx + u, hy + 2, 1, 12 + (u + t) % 2, dim) }
    else if (side) { p.rect(hx - 2, hy, 5, 9, cool); curve(p, [[hx, hy + 3], [hx - 3, hy + 8], [hx - 6 - sway, hy + 11], [hx - 9 - sway, hy + 11 + sway]], q => 2.4 - q * 1.6, q => (q > 0.5 ? dim : cool)); p.rect(hx - 1, hy + 4, 1, 5, dim) }
    else { p.rect(hx - 2, hy, 3, 11 + sway, cool); p.rect(hx + 7, hy, 3, 11 - sway, dim); p.rect(hx - 2, hy + 5, 1, 6, dim) }
  } },

  /** A bell of glass and moonlight with a mild look, trailing far more of itself than it seems to have, with sparks running down. It keeps a boot of the last one it sent home. */
  manOWar: { w: 52, h: 62, body: 39, flies: true, glow: 0.4, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = step % 4, squeeze = t % 2, cx = side ? 34 : 26, y = 16 - squeeze, rx = 13 - squeeze, ry = 11 + squeeze, glass = hex('#a9d8ff'), pale = hex('#e8f7ff'), deep = hex('#5b8ae0'), indigo = hex('#3d3fa0'), violet = hex('#6a5cc8')
    const strand = (x: number, reach: number, long: number, i: number, thick: boolean) => {
      const w = ((i + t) % 4 < 2 ? 1 : -1) * 2.4, pts: Spot[] = side ? [[x, y + 6], [x - reach * 0.2 + w * 0.5, y + 6 + long * 0.38], [x - reach * 0.55 - w * 0.5, y + 6 + long * 0.7 + w * 0.6], [x - reach, y + 6 + long + w * 0.6]] : [[x, y + 6], [x + w + reach * 0.3, y + 6 + long * 0.35], [x - w + reach * 0.7, y + 6 + long * 0.7], [x + w + reach, y + 6 + long]]
      curve(p, pts, q => (thick ? 1.7 - q * 0.8 : 1.15 - q * 0.3), q => { const k = (Math.round(q * 60) - t * 4 + i * 5 + 64) % 16; return k < 2 ? WHITE : k < 4 ? glass : i % 2 ? indigo : violet })
      return along(pts, 1)
    }
    const all = side ? [[-9, 21, 24], [-5, 24, 31], [-1, 19, 36], [3, 16, 30], [7, 12, 33], [9, 6, 25]] : [[-10, -9, 26], [-7, -7, 33], [-3, -3, 30], [1, 2, 38], [4, 5, 30], [8, 8, 34], [10, 11, 24]]
    const ends = all.map(([x, r, long], i) => strand(cx + x, r, long, i, i % 2 === 1))
    // Frills under the bell, thicker and paler than the rest.
    for (const u of [-5, 0, 5]) curve(p, [[cx + u, y + 6], [cx + u + (t % 2 ? 1 : -1) - (side ? 2 : 0), y + 13], [cx + u + (t % 2 ? -1 : 1) - (side ? 6 : 0), y + 20]], q => 3.2 - q * 2.2, () => (a, b) => (a < cx + u - (side ? (b - y - 6) * 0.42 : 0) ? pale : b > y + 16 ? deep : glass))
    const round = ball(glass, cx, y, rx, ry) as (a: number, b: number) => RGB
    // The bell: scalloped at the hem, with a shine on it.
    p.ellipse(cx, y, rx, ry, (a, b) => (b > y + 5 ? null : round(a, b)))
    p.rect(cx - rx, y + 3, rx * 2, 2, deep); for (let i = 0; i < 6; i++) p.ellipse(cx - rx + 2.2 + i * (rx * 2 - 4.4) / 5, y + 5.5, 2.4, 2.4, i % 2 ? glass : pale)
    p.ellipse(cx - 1, y - 4, rx * 0.55, ry * 0.4, pale); p.rect(cx - 7, y - 6, 3, 2, WHITE); p.rect(cx - 8, y - 4, 1, 3, WHITE)
    const [bx, by] = ends[side ? 4 : back ? 1 : 5], lean = t % 2, leather = hex('#8f5a34')
    p.rect(bx - 2, by - 4, 5, 6, leather); p.rect(bx - 2, by - 4, 5, 1, lit(leather, 1.4)); p.rect(bx - 2, by + 1, 8 - lean, 3, leather); p.rect(bx - 2, by + 4, 8 - lean, 1, lit(leather, 0.5)); p.rect(bx + 2, by - 3, 1, 4, lit(leather, 0.7))
    if (back) return
    const ink = hex('#1d2560')
    for (const u of side ? [2, 8] : [-6, 4]) { if (t === 3) p.rect(cx + u, y + 1, 2, 1, ink); else { p.rect(cx + u, y - 1, 2, 3, ink); p.set(cx + u, y - 1, WHITE) } }
    p.rect(cx + (side ? 5 : -1), y + 2, 2, 1, ink)
  }, spark(p, view, step) {
    const cx = view === 'side' ? 34 : 26, t = step % 4, x = [cx - 17, cx + 14, cx - 13, cx + 12][t], y = [24, 30, 38, 22][t]
    for (const [u, v] of [[0, 0], [1, 1], [0, 2], [1, 3], [2, 4], [1, 5]]) p.set(x + u, y + v, hex('#f4fbff')); p.set(x + 2, y + 1, hex('#8fd0ff')); p.set(x, y + 4, hex('#8fd0ff'))
  } },

  /** All turban, black and pleated with a red band down the front, above a face that has never once whispered; plum robes, a red sash hung with jewels, gold hoops, and a scimitar as long as he is. */
  nekrataal: { w: 54, h: 58, body: 35, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 23 : back ? 25 : 29, foot = 56, s = legs(step), dip = sink(step), skin = hex('#7b4630'), plum = hex('#8e2f93'), red = hex('#cf2a35'), cloth = hex('#2b2734'), sheen = hex('#5d5870'), steel = hex('#a9afbd')
    const top = foot - 20 + dip, hip = foot - 8, bw = side ? 11 : 16
    const scimitar = (x: number, y: number, d: number) => {
      curve(p, [[x, y - 2], [x - d * 1, y - 12], [x + d * 4, y - 23], [x + d * 13, y - 32]], q => (q < 0.75 ? 1.7 + q * 2 : (1 - q) * 12.8), () => steel, 70)
      curve(p, [[x - d * 1.4, y - 3], [x - d * 3, y - 12], [x + d * 1, y - 25], [x + d * 13, y - 33]], () => 0.9, () => hex('#eef2f8'), 70)
      curve(p, [[x + d * 1, y - 4], [x + d * 1, y - 12], [x + d * 6, y - 21], [x + d * 11, y - 28]], () => 0.9, () => hex('#6f7688'), 70)
      p.rect(x - 3, y - 3, 7, 2, GOLD); p.rect(x - 1, y - 1, 3, 5, hex('#8a5a2c')); p.rect(x - 1, y + 4, 3, 2, GOLD)
    }
    // Boots, then the robe over them.
    for (const d of [-1, 1]) { const f = d * s, x = side ? cx - 3 + f * 3 + (d > 0 ? 1 : 0) : cx + (d < 0 ? -6 : 1); p.rect(x, foot - 4 - (f > 0 ? 1 : 0), side ? 6 : 5, 4, d < 0 ? hex('#4a3040') : hex('#33202e')); p.rect(x + (side ? 5 : 1), foot - 1 - (f > 0 ? 1 : 0), side ? 3 : 3, 1, GOLD) }
    p.poly([[cx - bw / 2, top + 1], [cx + bw / 2, top + 1], [cx + bw / 2 + 2 + (side ? s : 0), foot - 3], [cx - bw / 2 - 2 - (side ? s : 0), foot - 3]], slab(plum, cx - bw / 2 - 2, bw + 4))
    for (const u of side ? [-3, 2] : [-5, -1, 4]) p.line(cx + u, hip - 3, cx + u * 1.3 + s, foot - 4, lit(plum, 0.62)); p.rect(cx - bw / 2 - 1, foot - 4, bw + 2, 1, red)
    p.rect(cx - bw / 2 + 1, top, bw - 2, 1, lit(plum, 1.2))
    // The sash goes over his left shoulder, with the stones on it.
    const jewels = [hex('#36c07a'), hex('#ff5a4d'), GOLD]
    if (side) { p.poly([[cx + 1, top], [cx + 5, top + 1], [cx + 5, top + 12], [cx + 1, top + 11]], red); for (let i = 0; i < 3; i++) p.rect(cx + 3, top + 3 + i * 3, 2, 2, jewels[i]) }
    else { const e = back ? -1 : 1; p.poly([[cx + e * 8, top], [cx + e * 3, top], [cx - e * 7, top + 11], [cx - e * 2, top + 12]], red); for (let i = 0; i < 4 && !back; i++) p.rect(cx + 4 - i * 3, top + 2 + i * 2.6, 2, 2, jewels[i % 3]) }
    p.rect(cx - bw / 2, hip - 1, bw, 2, lit(red, 0.72)); if (!back) p.rect(cx + (side ? 2 : -1), hip - 1, 3, 2, GOLD)
    const arm = (x0: number, y0: number, x1: number, y1: number, f: number) => { curve(p, [[x0, y0], [(x0 + x1) / 2, Math.max(y0, y1) + 2], [x1, y1]], q => 3 - q * 0.8, () => lit(plum, f)); p.rect(x1 - 2, y1 - 2, 4, 4, lit(skin, f)); p.rect(x1 - 2, y1 + 1, 4, 1, GOLD) }
    const hx = cx - 5 + (side ? 2 : 0), hy = top - 10, loud = step % 2
    const up = [0, -2, 0, 1][step % 4]
    if (side) { scimitar(cx + 13, top + 5 + up, 1); arm(cx - 1, top + 4, cx + 13, top + 6 + up, 1.12) }
    else { const e = back ? 1 : -1, gx = cx + e * 13; scimitar(gx, top + 6 + up, e > 0 ? 1 : -1); arm(cx + e * 7, top + 4, gx, top + 7 + up, 1.12); arm(cx - e * 8, top + 4, cx - e * 9, top + 11 - up, 0.8) }
    // The head, then what is wound about it.
    p.rect(hx + 1, hy, 8, 11, skin); p.rect(hx, hy + 1, 10, 8, skin); p.rect(hx + 8, hy + 1, 2, 8, lit(skin, 0.75))
    if (!back) {
      const fx = side ? hx + 4 : hx + 1, fw = side ? 6 : 8
      p.rect(fx, hy + 2, fw, 1, INK); if (side) { p.rect(hx + 7, hy + 3, 2, 1, WHITE); p.rect(hx + 8, hy + 3, 1, 1, INK); p.rect(hx + 10, hy + 4, 1, 2, skin) } else { p.rect(hx + 2, hy + 3, 2, 1, WHITE); p.rect(hx + 6, hy + 3, 2, 1, WHITE); p.set(hx + 3, hy + 3, INK); p.set(hx + 6, hy + 3, INK); p.rect(hx + 4, hy + 4, 2, 1, lit(skin, 1.3)) }
      const mx = side ? hx + 6 : hx + 2, mw = side ? 4 : 6
      p.rect(mx, hy + 6, mw, 2 + loud * 2, hex('#4a0f18')); p.rect(mx, hy + 6, mw, 1, WHITE); if (loud) p.rect(mx + 1, hy + 9, mw - 2, 1, hex('#e06a6a'))
      p.rect(side ? hx + 7 : hx + 4, hy + 10 + loud, 2, 2, INK)
    }
    for (const x of side ? [hx + 2] : [hx - 2, hx + 9]) { p.rect(x, hy + 6, 3, 4, GOLD); p.rect(x + 1, hy + 7, 1, 2, back ? cloth : lit(plum, 0.5)) }
    const tx = side ? hx + 3.5 : cx, ty = hy - 5
    p.ellipse(tx, ty, side ? 10 : 11.5, 7.8, (a, b) => { const u = (a + 0.5 - tx) / 11.5, v = b - ty + 8, k = Math.abs(Math.round(u * 11 / (0.55 + v * 0.045))); return k % 4 === 2 ? sheen : u > 0.55 ? lit(cloth, 0.7) : cloth })
    p.rect(hx - (side ? 1 : 1), hy, side ? 11 : 12, 2, red); p.rect(hx - (side ? 1 : 1), hy + 1, side ? 11 : 12, 1, lit(red, 0.7))
    if (side) p.poly([[tx + 6, ty - 6], [tx + 9, ty - 3], [tx + 8, ty + 5], [tx + 5, ty + 5]], red)
    else if (!back) { p.poly([[cx - 2, ty - 7], [cx + 2, ty - 7], [cx + 3, ty], [cx + 2, ty + 5], [cx - 2, ty + 5], [cx - 3, ty]], red); p.rect(cx - 1, ty - 7, 1, 12, lit(red, 0.7)); p.rect(cx + 1, ty - 6, 1, 10, lit(red, 1.25)) }
    else { p.rect(hx, hy + 2, 10, 7, slab(cloth, hx, 10)); for (const u of [2, 5, 8]) p.rect(hx + u, hy + 2, 1, 8 + (u + step) % 2, sheen); p.rect(cx - 1, hy + 9, 3, 7, red); p.rect(cx + 1, hy + 9, 1, 7, lit(red, 0.7)); p.rect(cx - 1, hy + 16, 3, 1, GOLD) }
  } },

  /** Rising out of its own fire with both wings thrown up, yellow at the heart and red at the ends, and its beak open to tell everyone about it. */
  bogardanPhoenix: { w: 66, h: 64, body: 39, flies: true, glow: 0.6, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = step % 4, cx = side ? 36 : 33, beat = [0, 0.1, 0.02, -0.22][t], core = hex('#fff08a'), gold = hex('#ffcc2e'), amber = hex('#ff8f1f'), red = hex('#e8391c'), dark = hex('#a81d1a')
    const heat = (q: number): RGB => (q < 0.18 ? core : q < 0.42 ? gold : q < 0.66 ? amber : q < 0.88 ? red : dark)
    const wing = (x: number, y: number, d: number, back: number, cool: number) => {
      const a0 = 0.75 + beat, arm: Spot[] = [[x, y], [x + d * Math.cos(a0) * 8, y - Math.sin(a0) * 7], [x + d * Math.cos(a0 + 0.1) * 16, y - Math.sin(a0 + 0.1) * 16]]
      for (let i = 0; i <= 9; i++) {
        const u = i / 9, b = along(arm, u), a = -0.45 + u * (1.75 + back) + beat * 0.7, long = 10 + 8 * Math.sin(u * 2.2) + ((i + t) % 2) * 2.5, e: Spot = [b[0] + d * Math.cos(a) * long, b[1] - Math.sin(a) * long]
        curve(p, [b, [(b[0] + e[0]) / 2 + d * 1.5, (b[1] + e[1]) / 2 + 1], e], q => 2.6 - q * 1.9, q => heat(q * 0.85 + u * 0.12 + (i % 2) * 0.1 + cool), 40)
      }
      curve(p, arm, q => 3 - q * 1.2, q => heat(q * 0.3 + cool))
    }
    const y = 39
    // Fire in place of a tail and feet.
    const tongue = (x: number, h: number, i: number, f: RGB, w: number) => { const k = (i + t) % 2 ? 1 : -1; curve(p, [[x * 0.45 + cx * 0.55, y + 4], [x + k, y + 4 + h * 0.5], [x - k * 1.5 - (side ? h * 0.3 : 0), y + 4 + h]], q => w * (1 - q) + 0.6, () => f) }
    for (const [i, u] of (side ? [-14, -10, -5, 0, 4, 8] : [-13, -8, -3, 3, 8, 13]).entries()) tongue(cx + u, 14 + [0, 4, 6, 5, 6, 1][i] - (i + t) % 2 * 2, i, red, 4)
    for (const [i, u] of (side ? [-9, -4, 0, 4] : [-8, -3, 2, 7]).entries()) tongue(cx + u, 12 + [0, 5, 4, 1][i] - (i + t) % 2 * 2, i + 1, amber, 3.6)
    if (side) { wing(cx + 2, y - 5, -1, 0.2, 0.24); wing(cx - 2, y - 3, -1, -0.15, 0) } else if (!back) for (const d of [-1, 1]) wing(cx + d * 4, y - 2, d, 0, 0)
    p.ellipse(cx, y + 1, side ? 7.5 : 7, 9, gold)
    for (const [i, u] of [-4, 0, 4].entries()) tongue(cx + u, 9 + i % 2 * 4, i, core, 2.6)
    if (!back) for (let j = 0; j < 3; j++) for (let i = 0; i < 3 - (j % 2); i++) { const u = cx - 5 + i * 4 + (j % 2) * 2 + (side ? 2 : 0); p.rect(u, y - 5 + j * 3, 3, 1, amber); p.set(u + 1, y - 4 + j * 3, amber) }
    // Its head is always turned, so that one sees its good side.
    const d = back ? -1 : 1, nod = t % 2, hx = cx + d * (side ? 6 : 3), hy = y - 20 + nod, at = (u: number, w: number) => (d > 0 ? hx + u : hx - u - w + 1)
    curve(p, [[cx, y - 1], [cx - d * 2 + (side ? 4 : 0), y - 9], [hx - d * 1, hy + 2]], q => 5.4 - q * 1.8, q => (q < 0.4 ? gold : core))
    curve(p, [[cx - d * 4, y - 1], [cx - d * 6 + (side ? 4 : 0), y - 9], [hx - d * 5, hy + 1]], () => 1.2, () => amber)
    if (back) for (const e of [-1, 1]) wing(cx + e * 4, y - 2, e, 0, 0)
    // A crest of small flames.
    for (const [i, u] of [-1, -4, -6].entries()) curve(p, [[hx + d * (u + 2), hy - 1 + i * 2], [hx + d * (u - 2), hy - 5 + i * 2 - (i + t) % 2], [hx + d * (u - 7), hy - 7 + i * 4]], q => 2.1 - q, q => (q < 0.5 ? amber : red), 20)
    p.ellipse(hx, hy, 4.6, 4.4, core); p.rect(at(-3, 5), hy + 3, 5, 1, gold)
    const horn = hex('#c9541a'), wide = t === 3 ? 0 : 2
    p.poly(([[1, -4], [5, -7], [9, -7], [11, -5], [11, -2], [9, -4], [6, -3], [3, 0]] as Spot[]).map(([a, b]) => [hx + d * a + (d < 0 ? 1 : 0), hy + b - (wide ? 1 : 0)] as Spot), horn); p.poly(([[2, 1], [5, 0], [9, -1 + wide], [6, 2 + wide / 2], [2, 4]] as Spot[]).map(([a, b]) => [hx + d * a + (d < 0 ? 1 : 0), hy + b] as Spot), lit(horn, 0.75))
    if (!back) { p.rect(hx + 1, hy - 2, 2, 2, INK); p.rect(hx - 1, hy - 3, 4, 1, red) }
  }, spark(p, view, step) {
    const cx = view === 'side' ? 36 : 33
    for (let i = 0; i < 7; i++) { const k = (step * 5 + i * 11) % 40, x = cx - 20 + (i * 17) % 41 + (k % 2); if (!p.solid(x, 56 - k)) p.set(x, 56 - k, i % 2 ? hex('#ffd84a') : hex('#ff8a2c')) }
  } },

  /** Rust-red and shaggy, walking with both long arms in the air and its mouth wide open, delighted with the cog it has pulled out of something. A small yellow monkey has come along for the ride. */
  uktabiOrangutan: { w: 62, h: 64, body: 35, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 23 : 31, foot = 62, s = legs(step), dip = sink(step), fur = hex('#c4431f'), hi = hex('#e8703a'), lo = hex('#8a2817'), hide = hex('#8d6f58'), brow = hex('#5f4638'), iron = hex('#9fb0c6'), tan = hex('#e0b04a')
    const shag = (x0: number, x1: number, y0: number, h: number) => { for (let x = Math.round(x0); x < x1; x++) { const k = Math.abs((x * 7) % 5); p.rect(x, y0, 1, h - (k % 3), k === 1 ? lo : k === 3 ? hi : fur) } }
    const limb = (pts: Spot[], r0: number, r1: number, f: RGB) => curve(p, pts, q => r0 + (r1 - r0) * q, q => (a, b) => { const k = (a * 5 + Math.floor((b + a % 3) / 4) * 3) % 7; return k === 0 ? lit(f, 0.74) : k === 3 && q < 0.8 ? lit(f, 1.25) : f })
    // Hair hangs from the arm all along.
    const arm = (x: number, y: number, d: number, up: number, f: RGB, way: Spot[] = [[9, -1], [13, -10 - up * 0.5], [11, -20 - up]]) => {
      const pts: Spot[] = [[x, y], ...way.map(([u, v]) => [x + d * u, y + v] as Spot)], hand = along(pts, 1)
      for (let q = 0.08; q < 0.62; q += 0.05) { const [u, v] = along(pts, q); p.rect(u, v, 1, 6 + Math.round(q * 40) % 3, Math.round(q * 20) % 2 ? lit(f, 0.7) : f) }
      limb(pts, 4, 2.8, f); p.ellipse(hand[0], hand[1] - 1, 3, 2.6, brow); for (const u of [-2, 0, 2]) p.rect(hand[0] + u - 0.5, hand[1] - 5, 1, 3, brow); p.rect(hand[0] + d * -3, hand[1] - 2, 1, 2, brow)
      return hand
    }
    const cog = ([x, y]: Spot) => { const cy = y - 8; for (let i = 0; i < 8; i++) { const q = (i + (step % 2) / 2) * Math.PI / 4; p.rect(Math.round(x + Math.cos(q) * 5.6) - 1, Math.round(cy + Math.sin(q) * 5.6) - 1, 2, 2, iron) } p.ellipse(x + 0.5, cy + 0.5, 4.6, 4.6, ball(iron, x, cy, 4.6, 4.6)); p.ellipse(x + 0.5, cy + 0.5, 2, 2, INK) }
    const monkey = (x: number, y: number, look: 'peek' | 'ride' | 'cling') => {
      const pale = hex('#f6e3b0'), n = step % 2
      if (look === 'cling') { p.ellipse(x, y - n, 5.4, 5, lo); p.ellipse(x, y + 6, 6, 5.8, lo); for (const d of [-1, 1]) { p.line(x + d * 3, y + 4, x + d * 7, y + 1, tan, 2); p.line(x + d * 3, y + 8, x + d * 6, y + 11, tan, 2) } }
      if (look !== 'peek') { orb(p, x, y + 6, 4.4, 4.6, tan); curve(p, look === 'ride' ? [[x - 3, y + 9], [x - 7, y + 10 - n], [x - 9, y + 5], [x - 7 - n, y + 1]] : [[x, y + 9], [x + 3, y + 14], [x + 1 + n * 2, y + 18]], () => 0.9, () => hex('#b9872f')) }
      orb(p, x, y - n, 4, 3.8, tan); p.rect(x - 5, y - 1 - n, 1, 2, pale); p.rect(x + 4, y - 1 - n, 1, 2, pale)
      if (look === 'cling') return
      const u = look === 'ride' ? 1 : 0; p.rect(x - 2 + u, y - 1 - n, 4, 4, pale); p.set(x - 2 + u, y - n, INK); p.set(x + 1 + u, y - n, INK); p.rect(x - 1 + u, y + 2 - n, 2, 1, brow)
      if (look === 'ride') p.line(x + 2, y + 5, x + 6, y + 6, tan, 2)
    }
    const leg = (x: number, f: number, c: RGB) => { const lift = f > 0 ? 2 : 0; limb([[x, foot - 13 + dip], [x + (side ? f * 2 : 0), foot - 6], [x + (side ? f * 4 : 0), foot - 3 - lift]], 4.6, 3.4, c); p.rect(x + (side ? f * 4 : 0) - 4, foot - 2 - lift, side ? 10 : 8, 2, brow) }
    const y = foot - 19 + dip
    if (side) {
      arm(cx + 2, y - 6, 1, 0, lo, [[5, -8], [7, -17], [4 + s * 2, -25]]); leg(cx + 1, -s, lo)
      monkey(cx - 12, y - 11, 'ride')
      orb(p, cx, y + 2, 10.5, 11.5, fur); shag(cx - 9, cx + 9, y + 6, 8); leg(cx - 1, s, fur)
    } else {
      leg(cx - 7, s, fur); leg(cx + 7, -s, lit(fur, 0.84))
      if (!back) { orb(p, cx + 10, y - 11, 4, 5, tan); monkey(cx + 10, y - 18, 'peek') }
      orb(p, cx, y + 2, 12.5, 12, fur); shag(cx - 11, cx + 11, y + 8, 7); shag(cx - 9, cx + 9, y - 1, 5)
      cog(arm(cx + (back ? 9 : -9), y - 5, back ? 1 : -1, s * 3, back ? lit(fur, 0.9) : fur)); arm(cx + (back ? -9 : 9), y - 5, back ? -1 : 1, -s * 3, back ? fur : lit(fur, 0.9))
    }
    // The head: a bare face as round as a plate, and hair that won't lie down.
    const hx = cx + (side ? 7 : 0), hy = y - 12
    orb(p, hx, hy, 8, 8, fur); for (const [i, u] of [-4, -2, 0, 2, 4].entries()) p.line(hx + u, hy - 7, hx + u + (i % 2 ? 1 : -1), hy - 10 - (i + step) % 2, i % 2 ? hi : fur, 1)
    if (back) { shag(hx - 6, hx + 6, hy + 3, 7); monkey(cx, y - 1, 'cling'); return }
    if (side) { p.ellipse(hx + 3, hy + 1, 6, 6.4, hide); p.rect(hx + 1, hy - 4, 7, 2, brow); p.rect(hx + 5, hy - 2, 2, 2, INK); p.set(hx + 5, hy - 2, WHITE); p.rect(hx + 6, hy + 1, 5, 7, lit(hide, 1.12)); p.rect(hx + 6, hy + 2, 6, 5, hex('#5a1720')); p.rect(hx + 6, hy + 2, 6, 1, WHITE); p.rect(hx + 7, hy + 5, 4, 1, hex('#e07a72')); p.ellipse(hx + 2, hy + 9, 5, 3, lit(hide, 0.8)) }
    else {
      p.ellipse(hx, hy + 9, 7, 3.4, lit(hide, 0.76)); p.ellipse(hx, hy + 1, 7.4, 6.4, hide); p.rect(hx - 7, hy - 1, 2, 4, lit(hide, 0.8)); p.rect(hx + 5, hy - 1, 2, 4, lit(hide, 0.7))
      p.rect(hx - 5, hy - 4, 10, 2, brow); for (const u of [-4, 2]) { p.rect(hx + u, hy - 2, 2, 2, INK); p.set(hx + u, hy - 2, WHITE) }
      p.rect(hx - 1, hy + 1, 1, 1, INK); p.rect(hx + 1, hy + 1, 1, 1, INK)
      const wide = step === 3 ? 3 : 5
      p.rect(hx - 4, hy + 2, 8, wide + 1, lit(hide, 1.15)); p.rect(hx - 3, hy + 3, 6, wide, hex('#5a1720')); p.rect(hx - 3, hy + 3, 6, 1, WHITE); p.rect(hx - 2, hy + 1 + wide, 4, 1, hex('#e07a72'))
    }
    if (side) cog(arm(cx - 2, y - 3, 1, s * 3, fur, [[11, 7], [24, 5 - s], [28, -7 - s * 3]]))
  } },
} satisfies Record<string, Beast>
