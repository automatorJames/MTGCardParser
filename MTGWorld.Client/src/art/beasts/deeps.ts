import { hex, lit, mix, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, legs, orb, sink, slab, WHITE, WOOD } from './tools.ts'

// Those who live at the end of the dungeons (world/dungeons), each of the stuff their dungeon is of.

const SKIN = hex('#f2d3b0'), LACE = hex('#f7f3ea'), WAX = hex('#f5e6bf'), IRON = hex('#59505f'), TURNIP = hex('#efe6dc'), PURPLE = hex('#a8518e'), LEAF = hex('#5fae4c'), SEA = hex('#3f7f9c'), DRAWER = hex('#b9b3a4'), OLIVE = hex('#7d8a72')

/** Two eyes with something to say: looking so far to the side, and the lids so far down. */
function eyes(p: Pixels, x: number, y: number, apart: number, r: number, look: number, lid: number, skin: RGB, iris: RGB = INK) {
  for (const s of [-1, 1]) { const u = x + s * apart; p.ellipse(u, y, r, r, WHITE); p.ellipse(u + look, y + r * 0.15, r * 0.5, r * 0.5, iris); p.set(u + look - 1, y - 1, WHITE); if (lid > 0) p.rect(u - r, y - r, r * 2 + 1, Math.round(r * 2 * lid), lit(skin, 0.82)) }
}
/** An arm of one thickness, bent at the elbow. */
function arm(p: Pixels, x0: number, y0: number, x1: number, y1: number, x2: number, y2: number, w: number, f: RGB) {
  p.line(x0, y0, x1, y1, lit(f, 0.72), w); p.line(x1, y1, x2, y2, lit(f, 0.72), w); p.line(x0, y0 - 1, x1, y1 - 1, f, w - 1); p.line(x1, y1 - 1, x2, y2 - 1, f, w - 1)
}
const foot = (p: Pixels, x: number, y: number, f: RGB, d = 0, w = 5) => { p.ellipse(x + d * 2, y, w, 3, f); p.ellipse(x + d * 2 - 1, y - 1, w - 2, 1.6, lit(f, 1.25)) }

const ALL = {
  /** A great bell in a lace cap, who has never been rung: she has a face where the sound would come from, and feet for a clapper. */
  bigAgnes: { w: 76, h: 78, body: 27, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', d = side ? 1 : 0, s = legs(step), lean = s * 1.5, cx = 38 + lean, g = lit(GOLD, 1.02), lo = lit(GOLD, 0.62), y = sink(step)
    foot(p, 31 + s * 2, 74 - (s > 0 ? 2 : 0), hex('#7a3f5c'), d, 6); foot(p, 45 - s * 2, 74 - (s < 0 ? 2 : 0), hex('#7a3f5c'), d, 6)
    p.rect(29 + s * 2, 66, 4, 7, hex('#f0a8a0')); p.rect(43 - s * 2, 66, 4, 7, hex('#f0a8a0'))
    // The bell: a crown, shoulders, a waist, and a lip.
    const at = (v: number) => (v < 0.12 ? 12 + v * 50 : v < 0.7 ? 18 + (v - 0.12) * 11 : 24.5 + (v - 0.7) ** 1.4 * 42), top = 17 + y, high = 50 - y
    for (let v = 0; v < high; v++) { const w = at(v / high); for (let u = -Math.round(w); u <= w; u++) { const t = u / w + (v / high) * 0.18; p.set(cx + u + (lean * -0.5 * v) / high, top + v, t < -0.72 ? lit(g, 1.1) : t < -0.35 ? lit(g, 1.42) : t < 0.4 ? g : t < 0.78 ? lit(g, 0.8) : lo) } }
    for (const [v, c] of [[7, lo], [8, lit(g, 1.35)], [36, lo], [37, lit(g, 1.35)], [44, lo]] as const) { const w = at(v / high); p.rect(cx - w + 2, top + v, w * 2 - 3, 1, c) }
    // Embossed roses round her hem.
    for (let i = -3; i <= 3; i++) { p.ellipse(cx + i * 8, top + 40.5, 2, 2, lit(g, 1.35)); p.set(cx + i * 8, top + 41, lo) }
    // A lace cap with a bow.
    for (let i = -3; i <= 3; i++) p.ellipse(cx + i * 5.4, top + 3 + Math.abs(i) * 0.9, 4, 3.6, i % 2 ? LACE : lit(LACE, 0.9)); orb(p, cx, top - 2, 13, 7, LACE); p.rect(cx - 13, top + 1, 27, 2, hex('#d8546a'))
    p.poly([[cx, top - 8], [cx - 9, top - 13], [cx - 9, top - 4]], hex('#d8546a')); p.poly([[cx, top - 8], [cx + 9, top - 13], [cx + 9, top - 4]], hex('#b83a52')); p.ellipse(cx, top - 8, 2.4, 2.4, hex('#f07a8a'))
    if (!back) {
      const fx = cx + (side ? 9 : 0), fy = top + 17
      for (const k of [-1, 1]) if (!side || k > 0) p.ellipse(fx + k * 12, fy + 7, 4, 2.6, hex('#f08a6a'))
      if (side) { p.ellipse(fx + 5, fy, 4, 4.6, WHITE); p.ellipse(fx + 7, fy + 0.5, 2, 2.6, INK); p.rect(fx + 1, fy - 5, 9, 2, lo) } else { eyes(p, fx, fy, 7, 4.4, 0, step === 2 ? 0.45 : 0.12, g); for (const k of [-1, 1]) { p.line(fx + k * 11, fy - 7, fx + k * 4, fy - 6 - (step % 2), lo, 2); for (let i = 0; i < 3; i++) p.line(fx + k * (8 + i * 2), fy - 4, fx + k * (10 + i * 2.4), fy - 6, INK) } }
      // A mouth as wide as she is.
      p.ellipse(fx + (side ? 5 : 0), fy + 12, side ? 6 : 9, step === 1 ? 5 : 4, hex('#5a1f30')); p.ellipse(fx + (side ? 5 : 0), fy + 14, side ? 3.4 : 5, 2, hex('#e0606a')); p.rect(fx - (side ? 1 : 6), fy + 8, side ? 11 : 13, 2, LACE)
    }
    const w = 24; arm(p, cx - w + 2, top + 22, cx - w - 7, top + 28 + s, cx - w - 5, top + 36 + s * 2, 4, g); arm(p, cx + w - 4, top + 22, cx + w + 6, top + 28 - s, cx + w + 4, top + 36 - s * 2, 4, lit(g, 0.86))
    for (const [k, q] of [[-1, s], [1, -s]]) { p.ellipse(cx + k * (w + 5), top + 38 + q * 2, 3.6, 3.4, LACE); p.ellipse(cx + k * (w + 5), top + 40 + q * 2, 2.6, 2.4, SKIN) }
  } },

  /** An anglerfish in a cardigan, with a bun, half-moon spectacles, and her own lamp to read by. */
  missFathom: { w: 80, h: 78, body: 27, glow: 0.18, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), y = sink(step), cx = side ? 36 : 40, c = SEA, card = hex('#a85a6a'), lo = lit(c, 0.62)
    foot(p, cx - 7 + s * 3, 75 - (s > 0 ? 2 : 0), INK, side ? 1 : 0); foot(p, cx + 7 - s * 3, 75 - (s < 0 ? 2 : 0), INK, side ? 1 : 0)
    if (side) p.poly([[cx - 14, 52], [cx - 32, 42 + s * 2], [cx - 28, 54], [cx - 33, 66 + s * 2], [cx - 12, 62]], (u, v) => ((u + v) % 5 ? lo : lit(c, 0.9)))
    // A long skirt and the cardigan over it, buttoned up to where a neck would be.
    p.poly([[cx - 12, 56], [cx + 12, 56], [cx + 16, 74], [cx - 16, 74]], slab(hex('#3f3a5c'), cx - 16, 32)); for (let i = 0; i < 5; i++) p.line(cx - 10 + i * 5, 58, cx - 13 + i * 6.5, 73, hex('#2c2844'))
    p.poly([[cx - 14, 46 + y], [cx + 14, 46 + y], [cx + 15, 64], [cx - 15, 64]], ball(card, cx, 55, 16, 10)); if (!back) for (let i = 0; i < 3; i++) p.ellipse(cx + (side ? 7 : 0), 50 + i * 5, 1.4, 1.4, GOLD)
    // Her head, which is most of her.
    const hx = cx + (side ? 5 : 0), hy = 31 + y; p.ellipse(hx, hy, 26, 21, ball(c, hx, hy, 26, 21)); for (let i = 0; i < 16; i++) { const a = i * 2.4, q = 8 + (i % 4) * 4.6; p.ellipse(hx + Math.cos(a) * q * 1.1, hy - 4 + Math.sin(a) * q * 0.75, 1.2, 1, lo) }
    for (const k of side ? [-1] : [-1, 1]) p.poly([[hx + k * 24, hy - 3], [hx + k * 35, hy - 10 + s], [hx + k * 33, hy], [hx + k * 36, hy + 9 - s], [hx + k * 23, hy + 8]], (u, v) => ((v + Math.abs(u)) % 4 === 0 ? lo : lit(c, 1.18)))
    // A bun, with a pencil through it.
    orb(p, hx - (side ? 9 : 0), hy - 22, 9, 7, hex('#8d8aa8')); orb(p, hx - (side ? 9 : 0), hy - 29, 5.5, 5, hex('#a09cbc')); p.line(hx - (side ? 18 : 10), hy - 32, hx + (side ? 0 : 10), hy - 25, hex('#f0b040'), 2)
    // The rod she fishes with, and what hangs on it.
    const lx = hx + (side ? 26 : 13), ly = hy - 17 + (step % 2); p.line(hx + 3, hy - 19, hx + 12, hy - 27, lo, 2); p.line(hx + 12, hy - 27, lx, ly - 6, lo, 2)
    if (!back) {
      // A great many teeth, in a mouth that turns down.
      const mx = hx + (side ? 10 : 0), mw = side ? 15 : 20
      p.poly([[mx - mw, hy + 10], [mx, hy + 4], [mx + mw, hy + 10], [mx + mw * 0.7, hy + 18], [mx, hy + 20], [mx - mw * 0.7, hy + 18]], hex('#2a1230'))
      for (let i = -4; i <= 4; i++) { const u = mx + (i * mw) / 4.6; p.poly([[u - 2, hy + 5 + Math.abs(i) * 1.1], [u + 2, hy + 5 + Math.abs(i) * 1.1], [u, hy + 11 + (i % 2 ? 2 : 0) + Math.abs(i) * 0.5]], WHITE); if (i % 2) p.poly([[u - 2, hy + 19], [u + 2, hy + 19], [u, hy + 13]], lit(LACE, 0.95)) }
      const ex = hx + (side ? 13 : 0), ey = hy - 5
      if (side) { p.ellipse(ex, ey, 5.4, 5.4, WHITE); p.ellipse(ex + 2, ey + 1, 2.2, 2.6, INK); p.ellipse(ex, ey + 4, 6.4, 4.4, hex('#c8f0ff')); p.ellipse(ex + 1, ey + 3, 2.4, 2, INK); p.line(ex - 6, ey + 1, ex + 7, ey + 1, GOLD, 1); p.line(ex - 6, ey + 1, hx - 14, ey - 2, GOLD, 1) }
      else { eyes(p, ex, ey, 9.5, 5.4, 0, 0.3, c); for (const k of [-1, 1]) { p.ellipse(ex + k * 9.5, ey + 4, 6.6, 4.4, (_, v) => (v < ey + 1 ? null : hex('#c8f0ff'))); p.ellipse(ex + k * 9.5, ey + 4, 2.2, 1.8, INK); p.line(ex + k * 3, ey + 1, ex + k * 16, ey + 1, GOLD, 1) } p.line(ex - 3, ey + 1, ex + 3, ey + 1, GOLD, 1) }
    }
    // One finger to where her lips would be; and a book under the other arm.
    if (!back) { const k = side ? 1 : -1; arm(p, cx + k * 13, 50 + y, cx + k * 19, 58, cx + k * 11, 53 - (step === 2 ? 3 : 0), 4, card); p.rect(cx + k * 10 - 1, 46 - (step === 2 ? 3 : 0), 2, 6, lit(c, 1.15)) }
    if (!side) { const k = back ? -1 : 1; arm(p, cx + k * 13, 50 + y, cx + k * 19, 58, cx + k * 15, 64, 4, lit(card, 0.85)); p.rect(cx + k * 15 - 5, 58, 10, 12, hex('#3f9a7a')); p.rect(cx + k * 15 - 4, 59, 8, 1, GOLD); p.rect(cx + k * 15 + 4, 59, 2, 10, LACE) }
  }, spark(p, view, step) { const side = view === 'side', hx = side ? 41 : 40, x = hx + (side ? 26 : 13), y = 14 + sink(step) + (step % 2); p.ellipse(x, y, 5, 5, hex('#7affd8')); p.ellipse(x, y, 3.2, 3.2, hex('#d8fff0')); p.ellipse(x - 1, y - 1, 1.4, 1.4, WHITE) } },

  /** The king of the candles, burning at both ends: a crown of little ones, a robe of his own drippings, and very tired eyes. */
  oldTallow: { w: 66, h: 90, body: 28, glow: 0.25, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 33, y = sink(step), s = legs(step), lo = lit(WAX, 0.68), mid = lit(WAX, 0.86)
    // The puddle he goes about in.
    p.ellipse(cx, 86, 24, 4, mid); p.ellipse(cx + s * 6, 86, 15, 3.4, WAX); p.ellipse(cx - 17 + s * 2, 85, 5, 2.4, WAX); p.ellipse(cx + 18 + s * 2, 87, 5, 2, lo)
    p.poly([[cx - 10, 26 + y], [cx + 10, 26 + y], [cx + 14, 60], [cx + 20, 86], [cx - 20, 86], [cx - 14, 60]], ball(WAX, cx, 55, 17, 36))
    // Runs and drips, no two alike.
    for (let i = 0; i < 9; i++) { const u = cx - 13 + i * 3.4, t = 34 + ((i * 7) % 5) * 5, n = 10 + ((i * 11) % 7) * 4; p.line(u, t, u + (i - 4) * 0.35, t + n, i % 2 ? lo : lit(WAX, 1.12), 2); p.ellipse(u + 0.8 + (i - 4) * 0.35, t + n, 1.8, 2.4, i % 2 ? lo : lit(WAX, 1.12)) }
    // An ermine of melted wax, clasped with a coin.
    for (let i = -4; i <= 4; i++) p.ellipse(cx + i * 3.7, 49 + y - Math.abs(i) * 0.9, 3, 3.6 + (i % 2 ? 2 : 0), i % 2 ? hex('#a03a4a') : hex('#7d2a40')); if (!back) { p.ellipse(cx + (side ? 5 : 0), 48 + y, 3, 3, GOLD); p.set(cx + (side ? 4 : -1), 47 + y, WHITE) }
    arm(p, cx - 13, 52 + y, cx - 21, 60 + s, cx - 18, 69 + s * 2, 5, WAX); arm(p, cx + 11, 52 + y, cx + 19, 58 - s, cx + 21, 48 - s, 5, mid)
    for (let i = 0; i < 3; i++) { p.line(cx - 19 + i * 2, 70 + s * 2, cx - 20 + i * 2, 75 + s * 2 + (i % 2), WAX, 1) }
    // A scepter, which is a snuffer, held a long way off.
    p.line(cx + 22, 74, cx + 22, 36, lit(GOLD, 0.8), 2); p.poly([[cx + 17, 38], [cx + 28, 38], [cx + 23, 28]], GOLD); p.ellipse(cx + 22, 47 - s, 3, 3, WAX)
    if (!back) {
      const fx = cx + (side ? 5 : 0), fy = 34 + y
      if (side) { p.ellipse(fx + 2, fy, 3, 3.4, WHITE); p.ellipse(fx + 3, fy + 1, 1.5, 1.8, INK); p.rect(fx - 1, fy - 4, 6, 3, mid) } else eyes(p, fx, fy, 4.6, 3, 0, 0.45, WAX)
      for (const k of side ? [1] : [-1, 1]) { p.ellipse(fx + k * 5, fy - 5 + (step === 2 ? -1 : 0), 4, 1.6, LACE); p.line(fx + k * 8, fy - 5, fx + k * 10, fy - 1, LACE, 2) }
      p.poly([[fx - 1, fy + 1], [fx + 3 + (side ? 3 : 0), fy + 6], [fx - 2, fy + 6]], lo); p.line(fx - 4, fy + 10, fx + 4, fy + 10 - (step === 2 ? 1 : 0), INK); p.line(fx - 5, fy + 9, fx - 5, fy + 13, LACE, 2); p.line(fx + 4, fy + 9, fx + 4, fy + 13, LACE, 2)
    }
    // His crown.
    p.rect(cx - 11, 23 + y, 23, 5, slab(GOLD, cx - 11, 23)); for (let i = 0; i < 5; i++) { p.rect(cx - 11 + i * 5, 16 + y + (i % 2) * 2, 3, 8, i % 2 ? hex('#d85a5a') : WAX) }
  }, spark(p, _, step) {
    const cx = 33, y = sink(step), t = [0, 1, -1, 1][step]
    for (let i = 0; i < 5; i++) { const u = cx - 10 + i * 5, v = 15 + y + (i % 2) * 2; if (i !== 2) { p.poly([[u - 1.5, v], [u + 1.6, v], [u + ((i + step) % 2 ? 1 : -1), v - 5]], EMBER); p.set(u, v - 1, FLAME) } }
    p.poly([[cx - 5, 15 + y], [cx + 5, 15 + y], [cx + 6, 8], [cx + t * 2, 0], [cx - 6, 8]], EMBER); p.poly([[cx - 3, 15 + y], [cx + 3, 15 + y], [cx + t, 5]], FLAME); p.ellipse(cx, 13 + y, 1.6, 2, WHITE)
    for (const [u, v] of [[-15, 84], [16, 85]]) { p.poly([[cx + u - 2, v], [cx + u + 2, v], [cx + u + t, v - 6]], EMBER); p.set(cx + u, v - 1, FLAME) }
  } },

  /** A stove, a pot and a grandmother all at once: a fire where others have an apron, a chimney for a hat, and a ladle. */
  motherCrucible: { w: 84, h: 88, body: 30, glow: 0.2, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), y = sink(step), cx = 42, c = IRON, hot = hex('#ff7a2a'), lo = lit(c, 0.6)
    for (const k of [-1, 1]) { const u = cx + k * 13 - k * s * 2, up = k * s > 0 ? 2 : 0; p.poly([[u - 4, 74], [u + 4, 74], [u + 6 + (side ? 3 : 0), 85 - up], [u - 6, 85 - up]], lo); p.rect(u - 6, 83 - up, 13 + (side ? 2 : 0), 3, lit(c, 1.3)) }
    // Her body is the pot.
    p.ellipse(cx, 58, 28, 22, ball(c, cx, 58, 28, 22)); p.rect(cx - 29, 43 + y, 59, 5, slab(lit(c, 1.25), cx - 29, 59)); for (let i = -4; i <= 4; i++) p.ellipse(cx + i * 6.6, 45.5 + y, 1.5, 1.5, lit(c, 1.7))
    if (!back) {
      const ax = cx + (side ? 9 : 0), aw = side ? 12 : 16
      // The door of the stove, with everything in it on the boil, and an apron round it with a pocket.
      p.poly([[ax - aw - 2, 50], [ax + aw + 2, 50], [ax + aw + 4, 78], [ax - aw - 4, 78]], (u, v) => ((u >> 2) + (v >> 2)) % 2 ? hex('#e8e0d4') : hex('#d05a50')); p.ellipse(ax, 63, aw - 1, 11, lo); p.ellipse(ax, 63, aw - 3, 9, hot); p.ellipse(ax, 65, aw - 6, 6, FLAME)
      for (let i = -2; i <= 2; i++) p.rect(ax + i * 5 - 1, 53, 2, 21, lit(c, 0.85)); p.rect(ax - aw + 1, 62, aw * 2 - 2, 2, lit(c, 0.85))
    } else { p.line(cx - 26, 50, cx + 26, 50, hex('#d05a50'), 3); p.poly([[cx, 51], [cx - 12, 44], [cx - 12, 58]], hex('#e8e0d4')); p.poly([[cx, 51], [cx + 12, 44], [cx + 12, 58]], hex('#d8cfc0')); p.rect(cx - 2, 49, 5, 5, hex('#d05a50')) }
    // A head like a kettle, rosy, with her hair up and the chimney on it.
    const hx = cx + (side ? 4 : 0), hy = 29 + y, face = mix(c, hex('#e08a6a'), 0.62); orb(p, hx, hy, 15, 14, face); for (let i = -3; i <= 3; i++) p.ellipse(hx + i * 4.6, hy - 9 + Math.abs(i) * 1.5, 4.2, 4.6, i % 2 ? hex('#c9c2cc') : hex('#e4dfe6')); if (back) orb(p, hx, hy - 2, 14, 12, hex('#d6d0da'))
    p.rect(hx - 5, hy - 26, 11, 13, slab(c, hx - 5, 11)); p.rect(hx - 7, hy - 28, 15, 4, slab(lit(c, 1.3), hx - 7, 15))
    if (!back) {
      const fx = hx + (side ? 5 : 0)
      if (side) { p.ellipse(fx + 2, hy, 3, 3.4, FLAME); p.ellipse(fx + 3, hy, 1.4, 1.8, INK) } else eyes(p, fx, hy, 6, 3.4, 0, 0.2, face, hex('#c23a1a'))
      for (const k of side ? [1] : [-1, 1]) { p.ellipse(fx + k * 9, hy + 6, 3, 2.2, hot); p.line(fx + k * 3, hy - 4, fx + k * 9, hy - 5, lit(c, 0.7), 2) }
      p.ellipse(fx + (side ? 6 : 0), hy + 4, 2.6, 2.2, lit(face, 1.2)); p.poly([[fx - 5, hy + 8], [fx + 6, hy + 8], [fx, hy + 12]], hex('#3a1420')); p.rect(fx - 2, hy + 8, 4, 1, WHITE)
    }
    // One hand on her hip, and the ladle in the other.
    const l = step === 2 ? -4 : 0; arm(p, cx - 25, 50 + y, cx - 35, 58, cx - 25, 65, 6, c); arm(p, cx + 24, 50 + y, cx + 34, 52 + l, cx + 33, 40 + l, 6, lit(c, 0.88)); orb(p, cx + 34, 38 + l, 4.4, 4.4, face); p.line(cx + 34, 50 + l, cx + 34, 18 + l, WOOD, 2); p.ellipse(cx + 34, 15 + l, 6.5, 5, lit(c, 1.5)); p.ellipse(cx + 34, 14 + l, 5, 3.4, hot)
  }, spark(p, view, step) { const hx = view === 'side' ? 46 : 42, y = 1 + sink(step); for (let i = 0; i < 3; i++) { const t = (step + i * 1.4) % 4; p.set(hx - 3 + i * 3, y + 3 - t, i % 2 ? FLAME : EMBER) } p.set(76, 10 + (step % 3), FLAME); p.set(73, 13 - step, EMBER) } },

  /** A turnip the size of a shed, in half-moon spectacles, with his roots for a beard and his hat growing out of his head. */
  grandfatherTurnip: { w: 80, h: 92, body: 30, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), y = sink(step), cx = 40, c = TURNIP, lo = lit(c, 0.7)
    foot(p, cx - 10 + s * 3, 88 - (s > 0 ? 2 : 0), hex('#8a5a3a'), side ? 1 : 0, 7); foot(p, cx + 10 - s * 3, 88 - (s < 0 ? 2 : 0), hex('#8a5a3a'), side ? 1 : 0, 7)
    // Leaves, tall and a little past their best.
    const sway = [0, 1.5, 0, -1.5][step]
    for (const [a, n, f] of [[-1.05, 26, 0.78], [1.05, 26, 0.72], [-0.6, 32, 0.95], [0.62, 31, 0.88], [-0.18, 36, 1.12], [0.24, 34, 1.02]]) { const x1 = cx + Math.sin(a) * n + sway, y1 = 36 + y - Math.cos(a) * n; p.line(cx + a * 5, 36 + y, x1, y1, hex('#d8e8b0'), 2); for (let i = 1; i < 7; i++) { const t = 0.34 + i * 0.11, u = cx + a * 5 + (x1 - cx - a * 5) * t, v = 36 + y + (y1 - 36 - y) * t, r = 5.6 - Math.abs(i - 3.4) * 0.9; p.ellipse(u - 2.4, v, r, r * 0.8, lit(LEAF, f)); p.ellipse(u + 2.6, v + 1, r * 0.8, r * 0.7, lit(LEAF, f * 0.82)) } p.line(cx + a * 5, 36 + y, x1, y1, hex('#c4dc92'), 1) }
    // The turnip itself: purple at the shoulders and white below, and round.
    p.ellipse(cx, 58 + y, 29, 25, (u, v) => { const t = ((u - cx) / 29) * 0.55 + ((v - 58) / 25) * 0.7, edge = 53 + Math.sin(u * 0.7) * 2.4 + Math.abs(u - cx) * 0.12, q = v < edge ? PURPLE : v < edge + 3 && (u + v) % 2 ? mix(c, PURPLE, 0.4) : c; return t < -0.42 ? lit(q, 1.22) : t > 0.4 ? lit(q, 0.72) : q })
    for (const v of [68, 74]) p.line(cx - 21 + (v - 68), v + y, cx - 10, v + 1 + y, lo); p.line(cx + 12, 72 + y, cx + 21, 70 + y, lit(lo, 0.9))
    if (back) { p.line(cx - 12, 50, cx + 14, 52, lit(PURPLE, 0.7)); return void cane(p, cx - 30, y, s) }
    const fx = cx + (side ? 10 : 0), fy = 56 + y
    if (side) { p.ellipse(fx + 4, fy, 4, 4, WHITE); p.ellipse(fx + 6, fy + 0.6, 1.8, 2, INK); p.rect(fx, fy - 5, 9, 3, PURPLE) } else eyes(p, fx, fy, 8, 4.2, 0, 0.32, PURPLE)
    for (const k of side ? [1] : [-1, 1]) { p.ellipse(fx + k * 8 - (side ? 3 : 0), fy - 7 + (step === 2 ? -1 : 0), 6.4, 2.6, LACE); p.ellipse(fx + k * 8 - (side ? 3 : 0), fy + 3, 5.6, 3.4, (_, v) => (v < fy + 1 ? null : hex('#d8f0ff'))); p.line(fx + k * 2, fy + 1, fx + k * 14, fy + 1, GOLD) }
    // A nose like a radish, and roots all down his front.
    for (let i = -5; i <= 5; i++) { if (side && i < -1) continue; const n = 15 - Math.abs(i) * 1.6 + ((i * i) % 3) * 2, u = fx + i * 2.8; p.line(u, fy + 10, u + i * 0.8 + (i % 2) * 2 + s, fy + 10 + n, i % 2 ? LACE : lit(LACE, 0.8), 2) }
    p.ellipse(fx - 6, fy + 10, 7, 3.4, LACE); p.ellipse(fx + 6, fy + 10, 7, 3.4, lit(LACE, 0.94)); orb(p, fx + (side ? 5 : 0), fy + 6, 4.6, 4, hex('#e0607a'))
    arm(p, cx + 25, 60 + y, cx + 33, 66, cx + 28, 72 - s, 4, lit(c, 0.9)); cane(p, cx - 30, y, s)
  } },

  /** The cabinet for whatever didn't belong: no two drawers alike, most of them open, and something looking out of each. */
  miscellaneous: { w: 84, h: 92, body: 30, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), y = sink(step), cx = 42, w = side ? 17 : 23, l = cx - w, c = OLIVE, lo = lit(c, 0.62)
    // It goes about on the legs of four other things.
    for (const [u, f, q] of [[-0.8, WOOD, s], [-0.25, GOLD, -s], [0.3, hex('#a04a5a'), s], [0.82, hex('#5a6a8a'), -s]] as [number, RGB, number][]) { const x = cx + u * w + q * 2; p.line(x, 76, x + q, 87 - (q > 0 ? 2 : 0), f, 3); p.ellipse(x + 1 + q, 88 - (q > 0 ? 2 : 0), 3, 1.8, lit(f, 0.7)) }
    p.rect(l, 20 + y, w * 2, 58 - y, slab(c, l, w * 2)); p.rect(l - 2, 17 + y, w * 2 + 4, 4, slab(lit(c, 1.25), l - 2, w * 2 + 4)); p.rect(l, 76, w * 2, 2, lo)
    if (back) { for (let i = 0; i < 3; i++) p.rect(l + 4, 26 + y + i * 17, w * 2 - 8, 1, lo); p.rect(cx - 8, 40 + y, 16, 10, LACE); for (let i = 0; i < 3; i++) p.rect(cx - 6, 42 + y + i * 3, 11 - i * 3, 1, INK) }
    else {
      const fx = side ? 6 : 0, drawer = (x: number, v: number, dw: number, h: number, f: RGB, out: number) => { if (out) p.rect(x + 1, v + h - 1, dw, out + 1, lit(f, 0.45)); p.rect(x, v + out, dw, h, slab(f, x, dw)); p.rect(x, v + out, dw, 1, lit(f, 1.35)); p.rect(x + dw / 2 - 3, v + out + h / 2 - 1, 6, 3, LACE); p.rect(x + dw / 2 - 2, v + out + h / 2 + 3, 4, 1, INK) }
      // Two drawers for eyes, each a different size, and one, hanging out, for a mouth.
      drawer(l + 3, 25 + y, w - 4, 13, DRAWER, 0); drawer(cx + 1, 23 + y, w - 4, 16, hex('#c08a5a'), 0)
      p.ellipse(l + 3 + (w - 4) / 2 + fx * 0.3, 31 + y, 5, 5, WHITE); p.ellipse(l + 4 + (w - 4) / 2 + fx * 0.6, 32 + y, 2.2, 2.4, INK); p.ellipse(cx + 1 + (w - 4) / 2 + fx * 0.3, 31 + y, 6.4, 6.4, WHITE); p.ellipse(cx + 2 + (w - 4) / 2 + fx * 0.6, 31.5 + y, 3, 3.2, INK); p.set(cx + 1 + (w - 4) / 2, 29 + y, WHITE)
      const jaw = step === 2 ? 7 : step % 2 ? 4 : 5; p.rect(l + 3, 43 + y, w * 2 - 6, jaw + 5, hex('#2a1a28'))
      for (let i = 0; i < 6; i++) { const u = l + 5 + i * ((w * 2 - 12) / 5.5); p.rect(u, 43 + y + (i % 2), 4, 7, i % 3 ? LACE : hex('#f0d890')); p.rect(u, 43 + y + (i % 2), 4, 2, [hex('#d0504a'), hex('#4a8ac0'), hex('#5aa85a')][i % 3]) }
      drawer(l + 2, 45 + y, w * 2 - 4, 10, hex('#8a9ab0'), jaw)
      drawer(l + 3, 64, w - 5, 11, hex('#b07a8a'), 0); drawer(cx, 65, w - 3, 10, hex('#c8b06a'), step === 1 ? 2 : 1)
      // A sock.
      p.line(l + 6, 63, l + 6, 71, hex('#d85a5a'), 3); p.line(l + 6, 71, l + 10, 72, hex('#d85a5a'), 3); p.rect(l + 6, 66, 3, 1, WHITE)
    }
    // On top of it: a bowler, a duck, and an umbrella that nobody ever came back for.
    const t = 17 + y; p.ellipse(cx - 10, t - 1, 9, 2, INK); p.ellipse(cx - 10, t - 4, 6, 5, hex('#3a3040')); p.rect(cx - 16, t - 4, 12, 2, hex('#a03a4a'))
    orb(p, cx + 7, t - 3, 6, 4, FLAME); orb(p, cx + 11, t - 8 + (step === 2 ? 1 : 0), 3.4, 3.4, FLAME); p.rect(cx + 14, t - 8, 3, 2, EMBER); p.set(cx + 12, t - 9, INK)
    p.line(cx + 18, t + 2, cx + 25, t - 15, hex('#5a4a8a'), 3); p.line(cx + 25, t - 15, cx + 28, t - 13, WOOD, 2)
    // Its arms are off two lamps.
    const steel = hex('#a8aeb8'), h = s * 2; arm(p, l, 42 + y, l - 11, 50 + h, l - 6, 60 + h, 3, steel); p.poly([[l - 10, 60 + h], [l - 2, 60 + h], [l + 1, 67 + h], [l - 13, 67 + h]], hex('#4f9a80')); arm(p, cx + w, 42 + y, cx + w + 11, 36 - h, cx + w + 8, 26 - h, 3, steel); p.poly([[cx + w + 4, 26 - h], [cx + w + 12, 26 - h], [cx + w + 15, 19 - h], [cx + w + 1, 19 - h]], hex('#d0704a'))
  } },
} satisfies Record<string, Beast>

/** The same with more room over its head. */
function roomier(b: Beast, by: number): Beast {
  const down = (p: Pixels): Pixels => Object.assign(Object.create(p) as Pixels, { set: (x: number, y: number, c: RGB, a?: number) => p.set(x, y + by, c, a) })
  return { ...b, h: b.h + by, paint: (p, view, step) => b.paint(down(p), view, step), ...(b.spark && { spark: (p, view, step) => b.spark!(down(p), view, step) }) }
}
export const DEEPS: Record<string, Beast> = { ...ALL, missFathom: roomier(ALL.missFathom, 9), grandfatherTurnip: roomier(ALL.grandfatherTurnip, 5), oldTallow: roomier(ALL.oldTallow, 2), motherCrucible: roomier(ALL.motherCrucible, 3) }

function cane(p: Pixels, x: number, y: number, s: number) { arm(p, x + 6, 60 + y, x - 2, 66, x, 64 + s, 4, TURNIP); p.line(x, 88, x, 60 + s, WOOD, 2); p.line(x, 60 + s, x + 4, 58 + s, WOOD, 2); p.ellipse(x + 1, 64 + s, 3, 3, TURNIP) }
