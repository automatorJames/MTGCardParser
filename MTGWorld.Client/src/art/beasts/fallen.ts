import { hex, lit, type Pixels, type RGB } from '../pixels.ts'
import { type Beast, GOLD, INK, legs, man, orb, sink, slab, STEEL, WHITE, WOOD } from './tools.ts'

const CRIMSON = hex('#cf3a40')

/** What a shield bears, from rows of letters: W white, G gold, K black. */
const stamp = (p: Pixels, x: number, y: number, rows: string[]) => rows.forEach((row, j) => [...row].forEach((c, i) => { const f = c === 'W' ? WHITE : c === 'G' ? GOLD : c === 'K' ? INK : null; if (f) p.set(x + i, y + j, f) }))
const SUN = ['....WW....', '.W..WW..W.', '..WWWWWW..', '..WGGGGW..', 'WWWGGGGWWW', 'WWWGGGGWWW', '..WGGGGW..', '..WWWWWW..', '.W..WW..W.', '....WW....']
const HAND = ['...K.K..', '.K.K.K..', '.K.K.K.K', '.K.K.K.K', '.KKKKKKK', 'K.KKKKKK', 'KKKKKKKK', '..KKKKK.', '...KKK..']

/** A long streamer from a helmet, blown out one way: thick at the root, forked by the wind at its end. */
const streamer = (p: Pixels, x: number, y: number, dir: number, len: number, step: number, f: RGB, wide = 3) => {
  for (let i = 0; i <= len; i++) { const t = i / len, v = y + Math.sin(t * 5 - step * 1.57) * 2 * t + t * 2; p.rect(x + dir * i, v, 1, Math.max(1, wide * (1 - t * 0.5)), i % 5 === 4 ? lit(f, 0.72) : f); p.set(x + dir * i, v, lit(f, 1.2)) }
}

/** Fallen Empires. */
export const FALLEN = {
  /** On foot behind a tall red shield with a white sun on it: a steel pot of a helmet, a red streamer, a white cloak and a lance. */
  orderOfLeitbur: { w: 48, h: 54, body: 33, paint(p, view, step) {
    const cx = 24, foot = 52, coat = hex('#a82c38'), mail = hex('#8b92a4'), white = hex('#f1f0ec'), side = view === 'side', back = view === 'back', t = legs(step), top = foot - 17 + sink(step)
    const shield = (x: number, y: number) => {
      const rim: [number, number][] = [[x - 5, y - 9], [x + 5, y - 9], [x + 7, y - 6], [x + 6, y + 2], [x + 0.5, y + 12], [x - 0.5, y + 12], [x - 6, y + 2], [x - 7, y - 6]]
      p.poly(rim, back ? lit(WOOD, 0.7) : GOLD); p.poly(rim.map(([u, v]) => [x + (u - x) * 0.8, y + (v - y) * 0.86]), back ? WOOD : (u: number) => (u > x + 2 ? lit(CRIMSON, 0.8) : CRIMSON))
      if (back) { p.rect(x - 5, y - 3, 10, 2, hex('#5a3a26')); return }
      stamp(p, x - 5, y - 6, SUN)
    }
    const lance = (x: number, y: number) => { const d = back ? 1 : -1; p.line(x, y + 14, x, y - 24, hex('#a87c4a')); p.poly([[x - 1, y - 24], [x + 0.5, y - 30], [x + 2, y - 24]], STEEL); p.poly([[x + (back ? 1 : 0), y - 23], [x + d * 9, y - 21 + t], [x + (back ? 1 : 0), y - 18]], white) }
    if (side) { lance(cx + 10, top + 4 - t); p.poly([[cx - 4, top - 1], [cx + 1, top - 1], [cx - 1, foot - 2], [cx - 11 - t, foot - 1]], slab(white, cx - 11, 14)) }
    else if (!back) { p.poly([[cx - 5, top], [cx + 5, top], [cx + 10 + t, foot - 1], [cx - 10 + t, foot - 1]], lit(white, 0.78)); lance(cx + 9, top + 4 - t) }
    else shield(cx + 10, top + 6 + t)
    const m = man(p, { cx, foot, view, step, skin: hex('#eec09a'), body: coat, legs: mail, trim: GOLD, sleeve: mail, bw: 10, torso: 8, leg: 9, bare: side ? 'both' : 'near', eye: INK }), { hx, hy } = m
    if (side) p.line(cx + 1, top + 2, cx + 9, top + 4 - t, mail, 3)
    if (back) { p.poly([[cx - 6, top - 1], [cx + 6, top - 1], [cx + 9 + t, foot - 1], [cx - 9 + t, foot - 1]], slab(white, cx - 9, 18)); p.line(cx, top + 4, cx + t, foot - 3, lit(white, 0.8)); lance(cx - 10, top + 4 + t); p.line(cx - 6, top + 2, cx - 10, top + 4 + t, mail, 3) }
    else { p.poly([[cx - 5, m.hip - 1], [cx + (side ? 4 : 5), m.hip - 1], [cx + (side ? 4 : 5) + t, m.hip + 4], [cx - 5 + t, m.hip + 4]], coat); if (!side) p.rect(m.r, top + 3 - t, 3, 3, mail) }
    // The helmet, with the visor up: a pot with a wide band.
    const pot = hex('#c4cbd8'); p.rect(hx - 1, hy - 4, 10, 6, slab(pot, hx - 1, 10)); p.rect(hx, hy - 5, 8, 1, lit(pot, 1.3)); p.rect(hx - 1, hy + 1, 10, 1, hex('#5d6476'))
    if (back) p.rect(hx - 1, hy + 2, 10, 6, slab(mail, hx - 1, 10)); else if (side) { p.rect(hx - 1, hy + 2, 5, 6, mail); p.rect(hx + 4, hy + 7, 4, 1, mail) } else { p.rect(hx - 1, hy + 2, 2, 6, mail); p.rect(hx + 7, hy + 2, 2, 6, lit(mail, 0.8)); p.rect(hx + 1, hy + 7, 6, 1, lit(mail, 0.9)) }
    streamer(p, side ? hx : back ? hx + 8 : hx + 4, hy - 7, side ? -1 : back ? 1 : -1, 13, step, CRIMSON, 4); p.rect(hx + 3, hy - 7, 3, 3, GOLD)
    if (!back) shield(side ? cx - 1 : cx - 10, top + (side ? 8 : 6) + t)
  } },

  /** Leitbur's rival in all things: a black centaur in red-edged plate, a horsetail on the helmet, a sickle, and a red shield with a black hand on it. */
  orderOfTheEbonHand: { w: 64, h: 54, body: 35, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = legs(step), foot = 52, coat = hex('#3a3444'), dim = hex('#262130'), plate = hex('#7d8299'), red = hex('#d9432f'), y = foot - 16 + sink(step), cx = side ? 24 : 32
    const shield = (x: number, v: number) => {
      const rim: [number, number][] = [[x - 7, v - 11], [x, v - 9], [x + 7, v - 11], [x + 6, v + 3], [x + 0.5, v + 11], [x - 0.5, v + 11], [x - 6, v + 3]]
      p.poly(rim, lit(plate, back ? 0.6 : 1.1)); p.poly(rim.map(([a, b]) => [x + (a - x) * 0.82, v + (b - v) * 0.86]), back ? dim : (a: number) => (a > x + 2 ? lit(red, 0.8) : red))
      if (back) { p.rect(x - 4, v - 3, 8, 2, plate); return }
      stamp(p, x - 4, v - 6, HAND)
    }
    const leg = (x: number, d: number, f: number) => { p.line(x, y + 2, x + d * 2, foot - 7, lit(coat, f), 4); p.line(x + d * 2, foot - 7, x + d * 4, foot - 2 - (d > 0 ? 1 : 0), lit(plate, f), 3); p.rect(x + d * 2, foot - 8, 4, 1, lit(red, f)); p.rect(x + d * 4 - 1, foot - 1 - (d > 0 ? 1 : 0), 5, 2, INK) }
    const sickle = (x: number, v: number, d: number) => { p.rect(x - 1, v - 1, 3, 3, coat); p.line(x, v, x + d, v - 3, WOOD, 2); for (let i = 0; i <= 14; i++) { const a = i / 14 * 3.3; p.rect(x + d * (4 - Math.cos(a) * 5) - (d < 0 ? 0 : 1), v - 5 - Math.sin(a) * 6, i > 10 ? 1 : 2, i > 10 ? 1 : 2, i % 4 === 1 ? WHITE : STEEL) } }
    // The tail, and then the legs.
    if (side) { p.line(cx - 11, y - 3, cx - 17, y - 5 + t, dim, 3); p.line(cx - 17, y - 5 + t, cx - 20, y + 3 - t, coat, 3); p.line(cx - 20, y + 3 - t, cx - 19, y + 9 - t, dim, 2); leg(cx - 7, -t, 0.7); leg(cx + 9, t, 0.7) }
    // A trunk on a barrel.
    const x = side ? cx + 10 : cx, top = y - 14
    if (side) shield(cx + 26, top + 7 + t); else if (back) shield(cx - 13, top + 6 - t)
    if (side) {
      orb(p, cx, y, 13, 6.6, coat); leg(cx - 10, t, 1); leg(cx + 6, -t, 1)
      for (let i = 0; i < 5; i++) { const u = cx - 11 + i * 4; p.poly([[u, y - 6], [u + 4, y - 7], [u + 4, y + 1], [u + 1, y + 2]], i % 2 ? plate : lit(plate, 0.78)); p.line(u, y - 6, u + 1, y + 2, red); p.line(u + 1, y + 2, u + 4, y + 1, red) }
    } else {
      for (const [u, d] of [[-10, -t], [6, t]]) { const b = foot - 4 - (d > 0 ? 1 : 0); p.rect(cx + u, y + 1, 4, b - y - 1, dim); p.rect(cx + u, b - 5, 4, 4, lit(plate, 0.55)); p.rect(cx + u, b - 1, 4, 2, INK) }
      for (const [u, d] of [[-6, t], [2, -t]]) { const up = d > 0 ? 2 : 0; p.rect(cx + u, y + 3, 4, foot - y - 9 - up, d > 0 ? dim : coat); p.rect(cx + u, foot - 7 - up, 4, 6, d > 0 ? lit(plate, 0.75) : plate); p.rect(cx + u, foot - 8 - up, 4, 1, red); p.rect(cx + u - 0.5, foot - 1 - up, 5, 2, INK) }
      orb(p, cx, y, 9.5, 7.5, coat)
      if (back) { for (let i = 0; i < 3; i++) { p.rect(cx - 6 + i * 0.5, y - 6 + i * 3, 12 - i, 2, i % 2 ? plate : lit(plate, 0.8)); p.rect(cx - 6 + i * 0.5, y - 4 + i * 3, 12 - i, 1, red) } p.line(cx - 1, y - 2, cx - 1 + t * 2, y + 10, dim, 3); p.line(cx, y - 2, cx + t * 2, y + 10, INK) }
      else { p.poly([[cx - 7, y - 4], [cx + 7, y - 4], [cx + 4, y + 4], [cx - 4, y + 4]], slab(plate, cx - 7, 14)); p.line(cx - 7, y - 3, cx - 4, y + 4, red); p.line(cx + 6, y - 3, cx + 3, y + 4, red); p.rect(cx - 3, y + 4, 7, 1, red); p.rect(cx - 1, y - 1, 3, 3, red) }
    }
    const w = side ? 8 : 12, l = x - w / 2
    p.poly([[l, top], [l + w, top], [l + w - 1.5, y - 3], [l + 1.5, y - 3]], slab(back ? lit(coat, 1.1) : plate, l, w)); p.rect(l + 1, y - 5, w - 2, 2, red)
    if (!back) { p.rect(l + 2, top + 4, w - 3, 1, dim); p.rect(l + 2, top + 7, w - 4, 1, dim); if (!side) p.rect(x, top + 1, 1, 8, dim) } else { p.rect(l + 1, top + 2, w - 2, 1, red); p.rect(l + 1, top + 5, w - 2, 1, red) }
    // The arms, banded to the elbow.
    const arm = (x0: number, x1: number, y1: number, f: number) => { const n = Math.abs(x1 - x0); for (let i = 0; i <= n; i++) p.rect(x0 + Math.sign(x1 - x0) * i, top + 1 + (y1 - top - 1) * i / n, 1, 4, i % 3 === 2 ? lit(red, f) : lit(plate, f)) }
    if (side) { arm(x + 3, x + 11, top + 5 + t, 0.75); arm(x - 1, x - 9, top + 2 - t, 1); sickle(x - 11, top + 3 - t, -1) }
    else { const d = back ? 1 : -1; arm(x + d * 5, x + d * 11, top + 2 - t, back ? 0.85 : 1); sickle(x + d * 13, top + 3 - t, d); arm(x - d * 5, x - d * 11, top + 4 + (back ? -t : t), back ? 1 : 0.85) }
    // A black face under a helmet, and the crest: a stiff brush with a horsetail tied to it.
    const hx = x - 4 + (side ? 1 : 0), hy = top - 8
    p.rect(hx, hy, 8, 8, dim); p.rect(hx + 1, hy + 7, 6, 2, INK); p.rect(hx - 1, hy - 1, 10, 3, slab(plate, hx - 1, 10)); p.rect(hx, hy - 3, 8, 2, lit(plate, 1.15)); p.rect(hx - 1, hy + 2, 10, 1, red)
    if (back) p.rect(hx - 1, hy + 3, 10, 4, slab(plate, hx - 1, 10)); else if (side) { p.rect(hx - 1, hy + 3, 4, 4, plate); p.rect(hx + 5, hy + 4, 2, 1, hex('#ffb04a')) } else { p.rect(hx - 1, hy + 3, 2, 4, plate); p.rect(hx + 7, hy + 3, 2, 4, lit(plate, 0.75)); p.rect(hx + 1, hy + 4, 2, 1, hex('#ffb04a')); p.rect(hx + 5, hy + 4, 2, 1, hex('#ffb04a')) }
    streamer(p, hx + 4, hy - 7, side ? -1 : back ? -1 : 1, 17, step, coat, 5); p.poly([[hx + 2, hy - 3], [hx + 0, hy - 8], [hx + 8, hy - 8], [hx + 6, hy - 3]], dim); p.rect(hx + 2, hy - 4, 4, 1, red)
    if (view === 'front') shield(cx + 13, top + 7 + t)
  } },

  /** A lobster that stands up: a pointed shell of a head, stalked eyes with a scowl, long feelers, and two claws held up to snap. */
  homarid: { w: 66, h: 56, body: 35, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = legs(step), foot = 54, dip = sink(step), shell = hex('#e2583a'), dark = hex('#a3352c'), pale = hex('#ff9f73'), cx = side ? 27 : 33, y = foot - 24 + dip
    /** A claw with its two fingers up, more or less open. */
    const claw = (x: number, v: number, d: number, big: number, open: number, f: RGB) => {
      p.poly([[x - d * 4 * big, v], [x - d * (4 + open) * big, v - 6 * big], [x - d * (1 + open) * big, v - 11 * big], [x - d * open * 0.6, v - 3]], f); p.poly([[x + d * 4 * big, v], [x + d * (4 + open * 0.6) * big, v - 5 * big], [x + d * (2 + open * 0.6) * big, v - 9 * big], [x + d * open * 0.4, v - 3]], lit(f, 0.78))
      orb(p, x, v, 4.6 * big, 4 * big, f); p.set(x - 2, v - 1, pale); p.set(x + 1, v + 1, lit(f, 0.6))
    }
    const limb = (pts: [number, number][], f: RGB, wide: number) => { for (let i = 0; i + 1 < pts.length; i++) p.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], f, wide); for (const [u, v] of pts.slice(1, -1)) p.rect(u, v, wide, 2, lit(f, 1.25)) }
    const feeler = (x: number, v: number, d: number, f: RGB) => { for (let i = 0; i <= 18; i++) { const a = i / 18; p.set(x + d * (a * 17 + Math.sin(a * 3) * 2), v - Math.sin(a * 2.7) * 8 + a * a * 5 + Math.sin(a * 4 - step * 1.57) * a * 1.6, f) } }
    const eye = (x: number, v: number, d: number) => { p.line(x - d * 3, v + 3, x, v + 1, dark, 2); p.rect(x - 1, v - 2, 4, 4, back ? shell : hex('#ffe9a8')); if (!back) { p.rect(x + (side ? 2 : d > 0 ? 0 : 1), v - 1, 1, 3, INK); p.rect(x + (side ? 1 : d > 0 ? 0 : 1), v - 1, 2, 1, INK); p.line(x + (d > 0 ? 2 : -1), v - 3, x + (d > 0 ? -1 : 2), v - 2, dark) } }
    const spikes = (x: number, v: number, d: number, f: RGB) => { p.ellipse(x, v + 1, 5.6, 4.6, dark); orb(p, x, v, 4.8, 4, f); for (const [a, b] of [[-3, -3], [0, -4], [3, -3]]) p.line(x + a, v + b + 1, x + a + d, v + b - 1, pale) }
    if (side) {
      // The tail curls under behind.
      for (const [u, v, q] of [[-5, 9, 5.4], [-9, 13, 4.8], [-13, 16, 4]]) { orb(p, cx + u, y + v, q, q - 0.8, shell); p.line(cx + u - 2, y + v - q + 1, cx + u - 4, y + v + 1, dark) }
      p.poly([[cx - 14, y + 14 - dip], [cx - 23, y + 14 - t], [cx - 24, y + 21 - dip], [cx - 14, y + 20 - dip]], pale); for (const v of [15, 18]) p.line(cx - 15, y + 17 - dip, cx - 23, y + v - (v === 15 ? t : 0), dark)
      limb([[cx + 1, y + 9], [cx + 5 - t * 2, y + 15], [cx - t * 5, foot - (t < 0 ? 2 : 0)]], dark, 4); p.rect(cx - t * 5, foot - (t < 0 ? 2 : 0), 5, 1, dark)
      limb([[cx + 8, y - 4], [cx + 17, y - 5], [cx + 20, y - 8 + t]], dark, 3); claw(cx + 22, y - 11 + t, -1, 0.95, step % 2 ? 0 : 3, lit(shell, 0.62))
      orb(p, cx + 1, y + 6, 6, 6.5, pale); for (let v = 3; v < 12; v += 3) p.rect(cx - 1, y + v, 8, 1, dark); orb(p, cx - 1, y - 2, 8, 7.4, shell)
      limb([[cx - 3, y + 9], [cx + 2 + t * 2, y + 15], [cx - 3 + t * 5, foot - (t > 0 ? 2 : 0)]], shell, 4); p.rect(cx - 3 + t * 5, foot - (t > 0 ? 2 : 0), 6, 1, dark)
    } else {
      const tail = () => { for (let i = 0; i < 4; i++) { const q = 7 - i; p.rect(cx - q, y + 8 + i * 3, q * 2, 3, slab(back ? shell : dark, cx - q, q * 2)); p.rect(cx - q, y + 10 + i * 3, q * 2, 1, back ? dark : lit(dark, 0.7)) } p.poly([[cx - 3, foot - 4], [cx + 3, foot - 4], [cx + 9 + t, foot], [cx - 9 + t, foot]], back ? pale : dark); if (back) for (const u of [-5, 0, 4]) p.line(cx, foot - 4, cx + u + t, foot, dark) }
      if (!back) tail()
      // It would rather go sideways: the feet part and close.
      for (const d of [-1, 1]) { const u = d * (11 + t * 3), up = d === t ? 2 : 0, f = d < 0 ? shell : lit(shell, 0.78); limb([[cx + d * 5 - 2, y + 9], [cx + d * 11 - 2, y + 13], [cx + u - 2, foot - up]], f, 4); p.rect(cx + u - 3, foot - up, 6, 1, dark) }
      p.poly([[cx - 7, y], [cx + 7, y], [cx + 5, y + 12], [cx - 5, y + 12]], slab(back ? shell : pale, cx - 7, 14)); for (let v = 4; v < 12; v += 3) p.rect(cx - 6, y + v, 12, 1, back ? dark : shell)
      orb(p, cx, y - 2, 10, 6.6, shell); if (!back) { p.line(cx - 7, y - 2, cx - 1, y + 2, dark); p.line(cx + 6, y - 2, cx, y + 2, dark) } else p.rect(cx - 0.5, y - 6, 1, 10, dark)
      if (back) tail()
    }
    const right = back ? 1 : -1
    if (!side) { for (const d of [-1, 1]) { const f = d < 0 ? shell : lit(shell, 0.85), lift = d * t * 1.5; limb([[cx + d * 10 - 1, y - 3], [cx + d * 18 - 1, y + 1], [cx + d * 19 - 1, y - 6 + lift]], f, 3); claw(cx + d * 20, y - 8 + lift, d, d === right ? 1.25 : 1, (step % 2 === 0) === (d === right) ? 3 : 0, f); spikes(cx + d * 10, y - 5, d, f) } }
    // The head comes up to a point.
    const hx = cx + (side ? 3 : 0), hy = y - 11
    if (side) feeler(hx + 3, hy - 3, -1, dark); else for (const d of [-1, 1]) feeler(hx + d * 2 - (d < 0 ? 0 : 1), hy - 4, d, dark)
    p.poly([[hx - 5.5, hy], [hx - 0.5 + (side ? 3 : 0), hy - 11], [hx + 0.5 + (side ? 3 : 0), hy - 11], [hx + 5.5, hy]], slab(shell, hx - 5, 11)); orb(p, hx, hy, 6, 5, shell)
    if (back) { p.rect(hx - 0.5, hy - 6, 1, 9, dark); p.rect(hx - 4, hy + 2, 8, 1, dark) } else { for (const u of side ? [2, 4, 6] : [-4, -2, 1, 3]) p.line(hx + u, hy + 2, hx + u + (side ? 1 : 0), hy + 5 + ((u + step) & 1), u % 4 ? pale : dark); p.rect(hx + (side ? 1 : -3), hy + 1, side ? 5 : 6, 2, dark) }
    if (side) { eye(hx + 4, hy - 4, 1); limb([[cx - 1, y - 3], [cx + 5, y + 3], [cx + 15, y + 2 - t]], shell, 4); claw(cx + 21, y - t, -1, 1.25, step % 2 ? 3 : 0, shell); spikes(cx - 1, y - 4, -1, shell) } else { eye(hx - 8, hy - 3, -1); eye(hx + 6, hy - 3, 1) }
  } },

  /** A great green hunchback, ears out wide, four arms: a fist pressed to its cheek, one dragging, and two little hands that wring each other for fear. */
  orgg: { w: 68, h: 54, body: 36, spark(p, view, step) {
    // It sweats.
    if (view !== 'back') { const side = view === 'side', x = side ? 52 : 47, y = (side ? 15 : 13) + step; p.rect(x, y, 2, 2, hex('#a8e4ff')); p.set(x, y - 1, hex('#d8f4ff')) }
  }, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = legs(step), foot = 52, y = foot - 20 + sink(step), cx = side ? 28 : 34, hide = hex('#8fa56c'), dim = hex('#66794e'), pale = hex('#bccb94'), bristle = hex('#9c4f2e'), deep = hex('#4a5a3c'), rag = hex('#a9823f')
    const ear = (x: number, v: number, d: number, f: RGB) => { const flap = step % 2 ? 2 : 0; p.poly([[x, v - 5], [x + d * 17, v - 8 + flap], [x + d * 9, v + 1], [x, v + 4]], f); if (!back) p.poly([[x + d * 3, v - 3], [x + d * 13, v - 6 + flap], [x + d * 7, v], [x + d * 2, v + 1]], deep) }
    const thick = (pts: [number, number][], f: RGB, w: number) => { for (let i = 0; i + 1 < pts.length; i++) p.line(pts[i][0] - w / 2, pts[i][1], pts[i + 1][0] - w / 2, pts[i + 1][1], f, w) }
    const fist = (x: number, v: number, f: RGB) => { orb(p, x, v, 5.4, 4.6, f); for (const u of [-3, 0, 3]) p.rect(x + u - 0.5, v - 1, 1, 4, lit(f, 0.66)) }
    const elbow = (x: number, v: number, f: RGB) => orb(p, x, v, 4.4, 4, f)
    const hairs = (pts: [number, number, number, number][]) => { for (const [a, b, c, d] of pts) p.line(cx + a, y + b, cx + a + c, y + b + d, bristle) }
    const leg = (x: number, d: number, f: RGB) => { p.rect(x - 5, y + 6, 10, foot - y - 7 - (d > 0 ? 2 : 0), f); p.rect(x - 6, foot - 2 - (d > 0 ? 2 : 0), 12, 3, f); for (const u of [-5, -1, 3]) p.rect(x + u, foot - (d > 0 ? 2 : 0), 2, 1, pale) }
    const teeth = (x: number, v: number, w: number) => { p.rect(x, v, w, 7, hex('#5a1c22')); for (let u = 0; u < w - 1; u += 3) { p.rect(x + u, v, 2, u % 2 ? 3 : 2, WHITE); p.rect(x + u + 1, v + 5, 2, 2, WHITE) } p.rect(x, v + 3, 1, 4, WHITE); p.rect(x + w - 2, v + 2, 2, 5, WHITE); p.rect(x + 2, v + 3, 1, 1, WHITE) }
    if (side) {
      // The far arms, then the hump, then the near ones.
      thick([[cx + 6, y - 6], [cx + 17 - t * 2, y + 4], [cx + 16 - t * 4, foot - 6]], dim, 7); fist(cx + 16 - t * 4, foot - 3, dim); leg(cx + 5 - t * 4, -t, dim)
      orb(p, cx - 2, y + 2, 14, 12, hide); orb(p, cx - 1, y - 7, 13, 10, hide); hairs([[-12, -9, -4, -3], [-10, -13, -3, -4], [-6, -16, -2, -4], [-2, -17, -1, -4], [2, -17, 0, -4], [-13, -5, -4, -1]])
      leg(cx - 6 + t * 4, t, hide); p.poly([[cx - 14, y + 7], [cx + 9, y + 7], [cx + 5, y + 14], [cx - 11, y + 14]], slab(rag, cx - 14, 24))
      const hx = cx + 13, hy = y - 8; 
      orb(p, hx, hy, 10, 9, hide); orb(p, hx + 2, hy + 6, 10, 6, hide); hairs([[8, -16, -1, -4], [12, -17, 0, -4], [16, -16, 1, -4]]); p.poly([[hx - 2, hy - 8], [hx - 21, hy - 11 + sink(step) * 2], [hx - 11, hy + 1], [hx - 2, hy + 4]], deep); ear(hx - 3, hy - 2, -1, lit(hide, 1.15))
      p.line(hx + 1, hy - 3, hx + 8, hy - 6, deep, 2); p.rect(hx + 3, hy - 2, 5, 3, hex('#ffb347')); p.rect(hx + (step < 2 ? 6 : 4), hy - 1, 2, 2, INK); p.rect(hx + 8, hy - 1, 4, 4, pale); p.set(hx + 10, hy + 2, dim); teeth(hx, hy + 3, 12)
      // Two small arms hold each other.
      const wring = step % 2; thick([[cx + 5, y + 3], [cx + 9, y + 9], [cx + 16, y + 6 + wring]], lit(hide, 1.15), 3); p.rect(cx + 14, y + 4 + wring, 5, 4, pale); p.rect(cx + 16, y + 5 + wring, 1, 3, dim)
      { const bent: [number, number][] = [[cx - 7, y - 5], [cx - 8, y + 4], [cx + 1, y + 2], [cx + 5, y - 4]]; thick(bent.map(([a, b]) => [a + 1, b + 2]), deep, 8); thick(bent, lit(hide, 1.05), 7) } fist(cx + 6, y - 6 - wring, pale); return
    }
    leg(cx - 8, t, hide); leg(cx + 8, -t, dim); orb(p, cx, y + 2, 16, 12, hide); p.poly([[cx - 13, y + 8], [cx + 13, y + 8], [cx + 7, y + 15], [cx - 7, y + 15]], slab(rag, cx - 13, 26))
    const d = back ? 1 : -1, hy = y - 8, far = back ? hide : dim
    hairs([[-13, -12, -2, -4], [-10, -14, -1, -4], [10, -14, 1, -4], [13, -12, 2, -4]]); orb(p, cx - 13, y - 7, 8, 7.5, hide); orb(p, cx + 13, y - 7, 8, 7.5, dim)
    thick([[cx - d * 17, y - 6], [cx - d * 24, y + 5], [cx - d * 23, foot - 7 + d * t]], far, 7); fist(cx - d * 23, foot - 4 + d * t, far)
    const near = back ? dim : hide, up = () => { thick([[cx + d * 17, y - 5], [cx + d * 25, y + 3], [cx + d * 15, y - 8]], near, 7); elbow(cx + d * 25, y + 3, near); fist(cx + d * 14, y - 9 - (step % 2), back ? near : pale) }
    if (back) up()
    ear(cx - 9, hy - 4, -1, lit(hide, 1.1)); ear(cx + 9, hy - 4, 1, back ? hide : dim)
    p.ellipse(cx, hy + (back ? 7 : 9), 12.5, back ? 5.6 : 6.5, back ? dim : deep); orb(p, cx, hy, 12, 11, hide); hairs([[-6, -17, -1, -4], [-3, -18, 0, -5], [0, -19, 0, -4], [3, -18, 0, -5], [6, -17, 1, -4]])
    if (back) { hairs([[-1, -10, -1, 3], [2, -8, 1, 3], [-1, -5, -1, 3], [2, -2, 1, 3], [0, 2, 0, 3]]); return }
    orb(p, cx, hy + 7, 12.5, 6.5, hide)
    // Its eyes go to whatever may be coming.
    p.line(cx - 9, hy - 4, cx - 2, hy - 7, deep, 2); p.line(cx + 7, hy - 4, cx, hy - 7, deep, 2); p.rect(cx - 9, hy - 3, 1, 1, deep); p.rect(cx + 8, hy - 3, 1, 1, deep); for (const x of [cx - 7, cx + 3]) { p.rect(x, hy - 3, 4, 3, hex('#ffb347')); p.rect(x + (step < 2 ? 2 : 0), hy - 2, 2, 2, INK) }
    p.rect(cx - 2, hy - 2, 4, 4, pale); p.set(cx - 2, hy + 1, dim); p.set(cx + 1, hy + 1, dim); teeth(cx - 8, hy + 3, 16)
    const wring = step % 2; for (const e of [-1, 1]) thick([[cx + e * 11, y + 5], [cx + e * 9, y + 11 + wring], [cx + e * 3, y + 9 + wring]], lit(hide, 1.12), 3); p.rect(cx - 4, y + 7 + wring, 5, 4, pale); p.rect(cx, y + 8 + wring, 4, 4, lit(pale, 0.85)); p.rect(cx - 2, y + 8 + wring, 1, 3, dim); p.rect(cx + 1, y + 9 + wring, 1, 3, dim)
    up()
  } },

  /** Pink ribbons of fungus down to the ground and orange beads for a head, a bone for a staff, and a small blue mushroom that hops along behind. */
  thallid: { w: 48, h: 46, body: 34, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = legs(step), foot = 44, pink = hex('#e08fd0'), plum = hex('#8a3f86'), rose = hex('#f4b8e6'), orange = hex('#ff8a3c'), cx = side ? 26 : back ? 21 : 27, dip = sink(step), top = foot - 24 + dip
    // The saproling.
    const mx = side ? 8 : back ? 39 : 8, my = foot, hop = step % 2 ? 3 : 0, cap = hex('#8fc4ec'), stem = hex('#e4f1fb')
    p.rect(mx - 2, my - 6 - hop, 5, 7, slab(stem, mx - 2, 5)); p.ellipse(mx + 0.5, my - 7 - hop, 5.4, 4, (_x: number, v: number) => (v > my - 6 - hop ? null : v < my - 9 - hop ? lit(cap, 1.35) : cap)); p.rect(mx - 2, my - 9 - hop, 2, 1, WHITE); p.rect(mx + 2, my - 8 - hop, 1, 1, WHITE)
    if (!back) { p.rect(mx + 1, my - 4 - hop, 1, 2, INK); if (!side) p.rect(mx - 1, my - 4 - hop, 1, 2, INK) }
    // The staff, out ahead.
    const gx = side ? cx + 15 : back ? cx - 15 : cx + 15, bone = hex('#d9c39a'), gy = top + 9 - t
    p.line(gx, foot - (t > 0 ? 1 : 0), gx, 13 + dip - t, bone, 2); p.line(gx + 1, foot - (t > 0 ? 1 : 0), gx + 1, 15 + dip - t, lit(bone, 0.72)); p.rect(gx - 1, 11 + dip - t, 3, 3, lit(bone, 1.2)); p.rect(gx, 8 + dip - t, 1, 3, lit(bone, 1.2))
    // Ribbons: from the neck, out, down, and up again at the tip.
    const ribbon = (out: number, lift: number, f: RGB) => { for (let i = 0; i <= 26; i++) { const a = i / 26, x = cx + out * (0.18 + 0.62 * a + 0.3 * a * a * a), v = top + (foot - top - lift) * a, w = a < 0.75 ? 4 : a < 0.92 ? 3 : 2; p.rect(x - w / 2, v, w, 1, f); p.set(x - w / 2, v, lit(f, 1.2)); if (w > 2) p.set(x + w / 2 - 0.5, v, lit(f, 0.76)) } p.rect(cx + out * 1.1 + Math.sign(out) * 1 - 0.5, foot - lift - 1, 2, 1, rose) }
    p.poly([[cx - 2, top], [cx + 2, top], [cx + 8, foot - 1], [cx - 8, foot - 1]], plum)
    const outs = side ? [-11, 9, -6, 4, -1] : [-12, 12, -7, 7, 0]; outs.forEach((o, i) => ribbon(o + (i % 2 ? t : -t), i % 2 ? (t > 0 ? 2 : 0) : t < 0 ? 2 : 0, i % 2 ? lit(pink, 0.84) : pink))
    const e = back ? -1 : 1; for (let i = 0; i <= 14; i++) { const a = i / 14; p.rect(cx + e * (2 + a * 12), top + 3 + Math.sin(a * 2.4) * 7 + (gy - top - 7.7) * a, 2, 4 - a * 1.5, i % 5 === 4 ? lit(pink, 0.8) : pink) } p.rect(gx - 1, gy - 1, 4, 3, rose)
    // The beads on their stalks; two of them look back at you.
    const hy = top - 5, nod = side ? 1 : 0
    p.poly([[cx - 6, hy], [cx + 6, hy], [cx + 2, top + 1], [cx - 2, top + 1]], (x: number) => ((x - cx) & 1 ? plum : pink))
    const bead = (u: number, v: number, q: number, k: number) => { const b = (step + k) % 4 === 1 ? 1 : 0; orb(p, cx + u + nod, hy + v + 1 - b, q + 0.7, q + 0.5, pink); orb(p, cx + u + nod, hy + v - b, q, q, orange); p.set(cx + u + nod - 1, hy + v - b - 1, hex('#ffd9a8')); return hy + v - b }
    for (const [u, v, q, k] of [[0, -8, 2.8, 0], [-6, -6, 2.4, 1], [6, -6, 2.4, 2], [-10, -2, 2.4, 3], [10, -2, 2.4, 0], [0, -3, 2.6, 2]]) bead(u, v, q, k)
    for (const [u, k] of side ? [[-4, 1], [5, 0]] : [[-4, 1], [4, 1]]) { const v = bead(u, 1, 3.4, k); if (!back && !(side && u < 0)) { p.rect(cx + u + nod - (side ? -1 : 1), v - 1, 2, 3, INK); p.set(cx + u + nod - (side ? -1 : 1), v - 1, WHITE) } }
  } },
} satisfies Record<string, Beast>
