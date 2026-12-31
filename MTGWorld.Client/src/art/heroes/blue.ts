import { hex, type RGB } from '../pixels.ts'
import { type Build, dress } from '../people/build.ts'
import { type Held, HIDE, knob, rod, WOOD } from '../people/held.ts'
import { band, belt, clothed, type Kit, legged, plain, skirted, sleeved } from '../people/parts.ts'
import { bright, dim, drape, globe, limb, metal, PART, type Pen, type Pt, type Ramp, ramp, tube } from '../people/pen.ts'
import { cap, CUTS, curtains, fall, hang, shawl } from '../people/hair.ts'
import type { Arm, Stance } from '../people/stance.ts'
import { type Calling, gem, INK, shoulders } from './kit.ts'

// Blue: the Archmage, who has read all of it, and the Mesmer, who would rather read you.

const WHITE: RGB = [255, 255, 255]
const ROBE = ramp(hex('#2f6cc4')), DEEP = ramp(hex('#20408c')), NIGHT = ramp(hex('#1d2f6e')), SKY = ramp(hex('#5fa4e0')), PALE = ramp(hex('#cfe0f4')), SILVER = metal(hex('#b9c6da')), GOLD = metal(hex('#e0b040')), STAR = hex('#fff2b0'), ORB = ramp(hex('#4fc0ee')), BEARD = ramp(hex('#e4e9f2'))
const star = (p: Pen, x: number, y: number, c: RGB = STAR, sewn = false) => { if (sewn && !(p.over(x, y + 1) && p.over(x, y - 1))) return; p.rect(x - 1, y, 3, 1, c); p.rect(x, y - 1, 1, 3, c) }
/** A shape by its corners about a point, which is mirrored if d is -1. */
const about = (p: Pen, x: number, y: number, d: number, pts: readonly Pt[], f: Parameters<Pen['poly']>[1]) => p.poly(pts.map(([u, v]) => [x + u * d, y + v]), f)
/** Something of the head that is painted before the body: on tiptoe, seen from the side, it looks the other way with the head. */
const turned = (k: Kit, f: () => void) => { if (k.s.turned) k.p.axis = k.s.hx + 8; f(); k.p.axis = null }
/** The side that is free of what is carried upright: 1 for the right. From the side it is the back. */
const freeSide = (s: Stance): number => (s.side ? -1 : (s.arms.find(a => a.aim[1] < -0.5)?.hand[0] ?? 0) > s.cx ? -1 : 1)

/** An orb that hangs in the air by itself, with a ring of light about it. */
const orb = (p: Pen, at: (on: number, aside?: number) => Pt, on: number, size: number) => knob(p, at as never, on, size, [ORB[0], ORB[1], ORB[2], ORB[3], WHITE])
/** His: a grown staff that ends in two crooked fingers, and the orb between them. */
const crook: Held = {
  carry: 'pole', long: 27,
  paint(p, at, { tail, step }) {
    rod(p, at, -tail, 13, 2.2, WOOD); rod(p, at, -3, 3, 2.8, HIDE); limb(p, at(6, 1), at(9, 1), 2.4, 2, WOOD, false)
    limb(p, at(12), at(17, -4.4), 2.6, 2, WOOD, false); limb(p, at(17, -4.4), at(22.5, -4), 2, 0.9, WOOD, false); limb(p, at(12), at(16, 3.8), 2.4, 1.9, WOOD, false); limb(p, at(16, 3.8), at(20, 4.2), 1.9, 0.9, WOOD, false)
    orb(p, at, 20.5 + (step % 2), 3.1)
  },
}
/** Hers: a rod of silver with a crescent moon on it that holds the orb. */
const moonstaff: Held = {
  carry: 'pole', long: 27,
  paint(p, at, { tail, step }) {
    rod(p, at, -tail, 15, 1.8, [SILVER[0], SILVER[1], SILVER[2], SILVER[3], SILVER[4]]); for (const u of [-3, 3, 11]) limb(p, at(u, -1), at(u, 1), 1.4, 1.4, GOLD, false)
    for (const d of [-1, 1]) { limb(p, at(15), at(18, 4 * d), 2.4, 2.2, bright(GOLD), false); limb(p, at(18, 4 * d), at(23, 3.6 * d), 2.2, 0.8, bright(GOLD), false) }
    orb(p, at, 21.5 + (step % 2), 2.7)
  },
}

/** A sleeve as wide as a trumpet, that hangs from the wrist. */
function bell(k: Kit, a: Arm, r: Ramp, rim: Ramp, inside: Ramp, long: number) {
  const { p, s } = k, far = !a.near && (s.side || s.half), c = far ? dim(r) : r, e = far ? dim(rim) : rim
  const x = a.hand[0] * 0.78 + a.elbow[0] * 0.22, y = a.hand[1] * 0.78 + a.elbow[1] * 0.22, end = Math.min(y + long, s.foot - 1), low = end - y
  const edge = (u: number) => end - Math.abs(u + 0.5 - x) * 0.75
  p.poly([[a.elbow[0] - 2.6, a.elbow[1] - 1], [a.elbow[0] + 2.6, a.elbow[1] - 1], [x + 3, y - 2], [x + 5, y + low - 3], [x, y + low + 1], [x - 5, y + low - 3], [x - 3, y - 2]], (u, v) => (v > edge(u) - 1 ? e[u < x ? 3 : 2] : v > edge(u) - 2.4 ? e[1] : Math.abs(u + 0.5 - x) < 1.6 && v > y + 1 ? inside[0] : tube(c, x - 5, 10)(u, v)))
  limb(p, a.hand, [a.hand[0], a.hand[1] + 0.1], 4.2, 4.2, far ? dim(k.t.skin) : k.t.skin)
}

/** An open book that keeps to the air beside whoever reads it. */
function book(p: Pen, x: number, y: number) {
  p.stamp(x - 6, y - 4, ['.ccc.....ccc.', 'cwwwc...cwwwc', 'cwlww.c.wwlwc', 'cwwllwcwllwwc', 'cwllwwcwwllwc', 'cwwwlwcwlwwwc', 'ccwwwwcwwwwcc', '..cccwgwccc..', '.....ccc.....'], { c: hex('#8a3f58'), w: hex('#f6eed8'), l: hex('#8fa2c8'), g: GOLD[4] })
}
/** A small world with a ring. */
function planet(p: Pen, x: number, y: number, size: number, r: Ramp, ring: Ramp | null) {
  p.ellipse(x, y, size, size, globe(r, x, y, size, size, true)); if (ring) { p.line(x - size - 1.4, y + 1, x + size + 1, y - 1, ring[3]); p.set(x - size - 1.4, y, ring[4]); p.set(x + size + 1, y, ring[1]) }
}

/** His hat: soft and too long, so that the point falls over, with a star at the end of it. */
function pointed(k: Kit) {
  const { p, s } = k, { hx, hy, turn } = s, cx = hx + 8, d = freeSide(s)
  about(p, cx, hy, d, [[-8, 1], [-6.5, -4], [-4, -10], [0, -14.5], [5, -15], [10, -12], [12.5, -6], [8.5, -8.5], [5.5, -8], [6.5, -4], [8, 1]], globe(DEEP, cx - 1, hy - 5, 10, 11))
  p.line(cx - 4 * d, hy - 6, cx + 3 * d, hy - 5, DEEP[1]); p.line(cx, hy - 10, cx + 5 * d, hy - 8, DEEP[1]); p.line(cx - 3 * d, hy - 7, cx + 3 * d, hy - 6, DEEP[3])
  star(p, cx - 3 * d + turn * 0.5, hy - 8.5); p.set(cx + 4 * d, hy - 12, PALE[3]); star(p, cx + Math.round(12.5 * d), hy - 4)
  p.rect(cx - 8, hy - 3, 16, 3, (x, y) => tube(y === hy - 3 ? [GOLD[1], GOLD[2], GOLD[3], GOLD[4], GOLD[4]] : ROBE, cx - 8, 16)(x, y)); if (!s.back) { const x = s.side ? cx + 3 : cx - 1 + turn; p.rect(x - 1, hy - 3, 4, 3, GOLD[2]); gem(k, x, hy - 3, '#58d0f0', 2, 3) }
  // The brim hangs at both ends.
  for (let u = -14; u < 14; u++) { const t = (u + 0.5) / 14, y = hy + Math.round(t * t * 3.6), x = cx + u + Math.round(turn * 0.5); p.set(x, y, DEEP[u < 6 ? 4 : 3]); p.rect(x, y + 1, 1, 1, DEEP[u < 5 ? 3 : 2]); if (Math.abs(u + 0.5) < 11) p.set(x, y + 2, DEEP[u < 4 ? 1 : 0]) }
}
/** His beard, down to the belt. */
function flowing(k: Kit) {
  const { p, s } = k, { hx, hy, side, turn } = s, r = BEARD, skin = k.t.skin
  const f = (x: number, y: number) => { const n = ((x + Math.round(Math.sin(y * 0.55) * 1.2)) % 4 + 4) % 4; return r[Math.max(1, (n === 0 ? 1 : n === 2 ? 3 : 2) - (x > hx + (side ? 14 : 11 + turn) ? 1 : 0))] }
  if (side) { p.poly([[hx + 8, hy + 8], [hx + 10, hy + 12], [hx + 16, hy + 12], [hx + 18, hy + 17], [hx + 17, hy + 22], [hx + 13, hy + 27], [hx + 11, hy + 21], [hx + 7, hy + 15]], f); p.rect(hx + 12, hy + 12, 5, 1, WHITE); p.rect(hx + 13, hy + 13, 3, 1, skin[0]); p.set(hx + 11, hy + 13, WHITE); return }
  const x = hx + turn
  p.poly([[x - (turn ? 0 : 0.5), hy + 8], [x + 2, hy + 12], [x + 14, hy + 12], [hx + 16.5, hy + 8], [hx + 16.5, hy + 15], [x + 14, hy + 20], [x + 11, hy + 24], [x + 8, hy + 28], [x + 5, hy + 24], [x + 2, hy + 20], [x - 0.5, hy + 15]], f)
  p.rect(x + 6, hy + 13, 4, 1, skin[0]); p.rect(x + 6, hy + 14, 4, 1, r[1])
  p.rect(x + 4, hy + 12, 3, 1, WHITE); p.rect(x + 9, hy + 12, 3, 1, WHITE); p.set(x + 7, hy + 12, r[2]); p.set(x + 8, hy + 12, r[2]); p.set(x + 3, hy + 13, WHITE); p.set(x + 4, hy + 13, WHITE); p.set(x + 11, hy + 13, r[3]); p.set(x + 12, hy + 13, r[3]); p.set(x + 2, hy + 14, r[3])
}

const archmage = (c: Build): Build => ({
  ...c, hold: crook,
  art: {
    behind(k) { plain.behind(k); const { p, s } = k, d = freeSide(s); book(p, s.cx + (s.half ? 18 : 19) * d, s.top - 4 - (s.step % 2)) },
    skirt(k) {
      const { p, s } = k, x = s.side ? s.cx + 4 : s.cx + s.turn, end = s.foot - (s.aloft ? 5 : 2)
      skirted(k, PALE, { long: 0.96, flare: 4.6, hem: GOLD, deep: 1, from: s.hip - 3 }); skirted(k, DEEP, { long: 0.84, flare: 4.6, hem: SILVER, deep: 1, from: s.hip - 3 }); skirted(k, ROBE, { long: 0.5, flare: 4, hem: GOLD, deep: 1, from: s.hip - 3 })
      if (!s.back) p.poly([[x - 2.5, s.hip - 3], [x + 2.5, s.hip - 3], [x + 3.5, end - 1], [x, end + 1], [x - 3.5, end - 1]], (u, v) => (Math.abs(u + 0.5 - x) > (s.side ? 1.8 : 2) ? GOLD[u < x ? 3 : 1] : PALE[v % 4 === 1 && Math.abs(u + 0.5 - x) < 1 ? 0 : u < x ? 3 : 2]))
      const y = s.hip + 2; for (const [u, v] of s.side ? [[-3, 0]] : [[-6, 0], [6, 0]]) star(p, s.cx + u, y + v, STAR, true); for (const [u, v] of s.side ? [[-6, 8]] : s.back ? [[-8, 8], [0, 7], [8, 8]] : [[-8, 8], [8, 8]]) if (!s.aloft) star(p, s.cx + u, y + v - 1, PALE[3], true)
    },
    trunk(k) { const { p, s } = k, x = s.side ? s.cx + 3 : s.cx + s.turn; band(k, s.top, s.hip, clothed(k, ROBE)); if (!s.back) p.rect(x - 2, s.top, s.side ? 3 : 4, s.hip - s.top, u => PALE[u < x ? 3 : 1]); belt(k, GOLD, SILVER) },
    arm(k, a) { sleeved(k, a, ROBE, { w: 5.6 }); bell(k, a, ROBE, PALE, DEEP, 10) },
    mantle(k) {
      const { p, s } = k, y = s.top, w = s.side ? 6.5 : s.sw + 4, m = s.cx + (s.back ? 0 : s.turn)
      // A short cape with a point before and behind.
      const low = (u: number) => y + 6 + 3.5 * (1 - Math.min(1, Math.abs(u + 0.5 - m) / w))
      p.poly([[s.cx - w + 4, y - 1], [s.cx + w - 4, y - 1], [s.cx + w - 1, y + 3], [s.cx + w, y + 7], [m, y + 10], [s.cx - w, y + 7], [s.cx - w + 1, y + 3]], (u, v) => (v > low(u) - 0.6 ? GOLD[u < m ? 3 : 1] : v > low(u) - 2 ? DEEP[1] : DEEP[u < s.cx - w * 0.6 ? 4 : u < s.cx - w * 0.2 ? 3 : u < s.cx + w * 0.6 ? 2 : 1]))
      for (const u of s.side ? [-2] : [-7, 7]) star(p, s.cx + u, y + 3)
    },
    head(k) {
      const { p, s, t } = k, { hx, hy, turn, side } = s
      plain.head(k)
      if (!s.back) {
        flowing(k)
        // Glad cheeks, and glasses cut in half, for the footnotes.
        p.part = PART.face; if (side) { p.rect(hx + 11, hy + 5, 5, 1, WHITE); p.rect(hx + 10, hy + 6, 2, 1, BEARD[2]) } else { p.rect(hx + 2 + turn, hy + 5, 4, 1, WHITE); p.rect(hx + 2 + turn, hy + 6, 2, 1, BEARD[2]); p.rect(hx + 10 + turn, hy + 5, 4, 1, WHITE); p.rect(hx + 12 + turn, hy + 6, turn ? 1 : 2, 1, BEARD[1]) }
        const c = t.skin[1]; if (side) p.rect(hx + 9, hy + 11, 3, 1, c); else { p.rect(hx + 2 + turn, hy + 11, 3, 1, c); p.rect(hx + 11 + turn, hy + 11, turn ? 2 : 3, 1, c) }
        if (side) { p.rect(hx + 11, hy + 10, 4, 1, GOLD[3]); p.rect(hx + 7, hy + 9, 4, 1, GOLD[1]) } else { p.rect(hx + 3 + turn, hy + 10, 3, 1, GOLD[3]); p.rect(hx + 10 + turn, hy + 10, turn ? 2 : 3, 1, GOLD[3]); p.rect(hx + 6 + turn, hy + 9, 1, 1, GOLD[2]); p.set(hx + 9 + turn, hy + 9, GOLD[2]) }
        p.part = PART.rest
      }
      pointed(k)
    },
  },
})

/** Her hair stands about her like a cloud, and there are stars in it. */
function cloud(k: Kit, ring: readonly Pt[], size: number) { const { p, s, t } = k, h = t.hair; for (const [u, v] of ring) { const x = s.hx + u, y = s.hy + v; p.ellipse(x, y, size, size, (a, b) => { const o = (a + 0.5 - x) * 0.6 + (b + 0.5 - y) * 0.75; return h[o < -size * 0.62 ? 4 : o < -size * 0.2 ? 3 : o < size * 0.42 ? 2 : 1] }) } }
/** A crescent moon that leans. */
function crescent(p: Pen, x: number, y: number, wide: number, r: Ramp) {
  for (let v = -8; v < 8; v++) for (let u = -8; u < 8; u++) { const a = (u + 0.5) / wide, b = v + 0.5, i = Math.hypot(a - 2.6, b + 2.4); if (Math.hypot(a, b) < 6.4 && i > 5) p.set(x + u, y + v, r[i < 6 ? 2 : u < 0 && v < 2 ? 4 : 3]) }
}

const starreader = (c: Build): Build => ({
  ...c, hold: moonstaff,
  art: {
    behind(k) {
      const { p, s } = k, up = s.step % 2
      if (!s.looks) turned(k, () => cloud(k, s.side ? [[-2, 14], [2, 17], [-4, 9], [-3, 4]] : [[-1, 15], [17, 15], [-3, 10], [19, 10], [-2, 5], [18, 5], [1, 0], [15, 0]], 4.4))
      const d = freeSide(s); planet(p, s.cx + 19 * d, s.top - 11 + up, 3, ramp(hex('#e0956a')), GOLD); planet(p, s.cx + 21 * d, s.top + 2 - up, 1.9, ramp(hex('#7fd8c8')), null); planet(p, s.cx + 16 * d, s.top - 20 - up, 1.6, PALE, null)
    },
    skirt(k) {
      const { p, s } = k, end = s.foot - (s.aloft ? 5 : 0)
      // Under the robe she wears the sky at night.
      skirted(k, NIGHT, { long: 0.97, flare: 6, hem: PALE, deep: 1, from: s.hip - 3 })
      for (const [u, v, c] of s.side ? [[4, -8, 0], [2, -4, 1], [5, -3, 0]] : [[-1, -9, 0], [2, -6, 1], [-2, -4, 1], [1, -3, 0], [-6, -3, 0], [7, -3, 0]]) p.set(s.cx + s.turn + u, end + v, c ? STAR : PALE[4])
      skirted(k, ROBE, { long: s.back ? 0.86 : 0.88, flare: 6.4, hem: GOLD, deep: 1, from: s.hip - 3, slit: true })
      if (s.back) { star(p, s.cx, s.hip + 6); star(p, s.cx - 6, s.hip + 4, PALE[3]); star(p, s.cx + 6, s.hip + 4, PALE[3]) }
    },
    trunk(k) {
      const { p, s } = k, m = s.side ? s.cx + 4 : s.cx + s.turn
      band(k, s.top, s.hip, clothed(k, ROBE))
      if (!s.back) { p.poly([[m - 4, s.top], [m + 4, s.top], [m + 1.5, s.hip - 2], [m - 1.5, s.hip - 2]], (x, y) => ((x + 0.5 < m - 3 + (y - s.top) * 0.2 || x + 0.5 > m + 3 - (y - s.top) * 0.2) ? GOLD[x < m ? 3 : 1] : NIGHT[2])); p.set(m, s.top + 6, STAR); p.set(m - 1, s.top + 8, PALE[4]); p.poly([[m - 2.6, s.top], [m + 2.6, s.top], [m, s.top + 4]], k.t.skin[2]) }
      belt(k, GOLD, SILVER)
      if (!s.back && !s.aloft && !s.sat) for (const u of [-1, 1]) p.rect(m + u - (u < 0 ? 1 : 0), s.hip, 1, 5 + u, GOLD[u < 0 ? 3 : 1])
    },
    arm(k, a) { sleeved(k, a, NIGHT, { w: 4.2 }); bell(k, a, SKY, GOLD, NIGHT, 11); if (a.near || !(k.s.side || k.s.half)) limb(k.p, a.hand, [a.hand[0], a.hand[1] + 0.1], 4, 4, k.t.skin) },
    mantle(k) {
      const { p, s } = k, y = s.top
      if (!s.side) for (const d of [-1, 1]) about(p, s.cx, y, d, [[3, -1], [8, -1], [12.5, 1.5], [10, 6], [6, 5]], (_, v) => (v > y + 4 ? GOLD[d < 0 ? 3 : 1] : SKY[d < 0 ? (v < y + 1 ? 4 : 3) : 2]))
      else p.poly([[s.cx - 5, y - 1], [s.cx + 4, y - 1], [s.cx + 5, y + 4], [s.cx - 6, y + 6]], (u, v) => (v > y + 3 ? GOLD[u < s.cx ? 3 : 1] : SKY[u < s.cx - 2 ? 4 : u < s.cx + 2 ? 3 : 2]))
      if (!s.back) gem(k, s.side ? s.cx + 4 : s.cx - 1 + s.turn, y + 4, '#58d0f0')
    },
    head(k) {
      const { p, s, t } = k, { hx, hy, turn, side, back, half } = s
      plain.head(k)
      if (back) {
        cloud(k, half ? [[-2, 6], [-2, 12], [12, 15], [3, 16]] : [[-2, 6], [18, 6], [-2, 12], [18, 12], [2, 16], [14, 16], [8, 17]], 4.4)
        // Curl upon curl, each with its light and its edge.
        const h = t.hair, w = half ? 0.8 : 1, x0 = hx + (half ? 6 : 8), puff = (x: number, y: number) => p.ellipse(x, y, 3.4, 3.4, (u, v) => { const a = u + 0.5 - x, b = v + 0.5 - y; return h[Math.hypot(a + 1, b + 1.2) < 1.3 ? 3 : a * 0.6 + b * 0.8 > 2.2 ? 0 : a * 0.6 + b * 0.8 > 1 ? 1 : x > x0 + 6 ? 1 : 2] })
        p.ellipse(x0, hy + 7, 10 * w, 10, h[1]); for (const [u, v] of [[-3, -1], [3, -1], [-7, 3], [-1, 3], [5, 3], [9, 5], [-9, 8], [-4, 8], [2, 8], [7, 9], [-7, 13], [-1, 13], [5, 13], [9, 13], [-4, 17], [2, 17]]) puff(x0 + u * w, hy + v)
      }
      for (const [u, v] of side ? [[2, 3], [-2, 9], [0, 15], [6, 0]] : back ? [[2, 4], [10, 9], [5, 14], [13, 3], [0, 11]] : [[0, 2], [16, 4], [-3, 9], [18, 12], [-1, 15]]) p.set(hx + u, hy + v, v % 2 ? STAR : PALE[4])
      crescent(p, side ? hx + 9 : hx + 8 + turn, hy - 8, side ? 0.75 : 1, bright(SILVER)); star(p, side ? hx + 11 : hx + 11 + turn, hy - 11)
      if (!back) { p.rect(side ? hx + 13 : hx + 7 + turn, hy + 3, 2, 1, GOLD[4]); p.rect(side ? hx + 7 : hx + turn - (turn ? -2 : 1), hy + 11, 1, 3, GOLD[4]); if (!side && !half) p.rect(hx + 16, hy + 11, 1, 3, GOLD[2]); p.set(side ? hx + 7 : hx + turn - (turn ? -2 : 1), hy + 14, t.skin[0]) }
    },
  },
})

/** Silk of midnight, which is lit violet and blue where it folds. */
const SILK: Ramp = [hex('#171238'), hex('#261f56'), hex('#362d78'), hex('#5148a4'), hex('#8a86e0')], PLUM: Ramp = [hex('#2a1348'), hex('#43206c'), hex('#623096'), hex('#8a4fc0'), hex('#c49af0')], TEAL: Ramp = [hex('#0d3f4c'), hex('#14626e'), hex('#1f8f9c'), hex('#40bcc2'), hex('#a4f0ea')]
const GOWN: Ramp = [hex('#33124e'), hex('#561f82'), hex('#7c35b4'), hex('#a55cd8'), hex('#d8b0f8')]
const SMIRK = hex('#5a2234'), LILAC = ramp(hex('#9a7ae0')), GLASS = hex('#c4f2ff'), PORCELAIN = ramp(hex('#e6e4f0')), HOSE = ramp(hex('#5a5488'))

/** A disc of gold with a spiral on it, that swings on a chain. */
const pendant: Held = {
  carry: 'low', long: 15,
  paint(p, at, { step }) {
    const g = metal(hex('#dcaa3c')), sway = step === 1 ? -1.5 : step === 3 ? 1.5 : 0; for (let i = 1; i < 8; i++) { const [x, y] = at(i, (sway * i) / 11); p.set(x, y, g[i % 2 ? 4 : 1]) }
    const [x, y] = at(11, sway), a = Math.round(x), b = Math.round(y); p.ellipse(a, b, 4, 4, globe(g, a, b, 4, 4)); p.stamp(a - 3, b - 3, ['.llll.', 'ldddll', 'dllldl', 'dldldl', 'dlldll', '.dddd.'], { l: LILAC[4], d: PLUM[1] })
  },
}
/** A glass with a silver handle, for whoever looks into it. */
const handglass: Held = {
  carry: 'low', long: 14,
  paint(p, at) {
    rod(p, at, -1, 5, 1.6, bright(SILVER)); const [x, y] = at(9); p.ellipse(x, y, 4, 4.5, globe(metal(hex('#8f8cc8')), x, y, 4, 4.5)); p.ellipse(x, y, 2.8, 3.2, (u, v) => { const d = u + v - Math.round(x + y); return d === -2 || d === -1 ? WHITE : d < 1 ? GLASS : d === 2 ? GLASS : TEAL[3] })
  },
}
/** A sliver of mirror in the air. */
const shard = (p: Pen, u: number, v: number, z: number) => p.poly([[u, v - z * 1.8], [u + z, v - z * 0.3], [u + z * 0.2, v + z * 1.8], [u - z, v + z * 0.2]], (a, b) => (a + b < u + v - 1.4 ? WHITE : a < u + 0.6 ? GLASS : TEAL[3]))
/** A peacock's feather, along a line that bends, with its eye at the end. */
function feather(p: Pen, pts: readonly Pt[], r: Ramp, size: number) {
  pts.slice(1).forEach((b, i) => limb(p, pts[i], b, 1.8 + i * 0.6, 2.4 + i * 0.6, r, false)); const x = Math.round(pts[pts.length - 1][0]), y = Math.round(pts[pts.length - 1][1])
  p.ellipse(x, y, size, size * 1.15, globe(r, x, y, size, size * 1.15)); p.rect(x - 1, y - 2, 2, 4, GOLD[3]); p.rect(x - 2, y - 1, 4, 2, GOLD[3]); p.rect(x - 1, y - 1, 2, 2, PLUM[0]); p.set(x - 1, y - 1, LILAC[3])
}

/** A long quill feather that bends from where it is stuck to its point: a light rib, barbs that slant away from it, and gaps where they part. */
function quill(p: Pen, a: Pt, by: Pt, tip: Pt, wide: number, r: Ramp, end: Ramp) {
  const n = Math.ceil(Math.hypot(tip[0] - a[0], tip[1] - a[1]) * 3), d = Math.sign(tip[0] - a[0]) || 1, rib: Pt[] = []
  for (let i = 0; i <= n; i++) {
    const t = i / n, q = 1 - t, x = q * q * a[0] + 2 * q * t * by[0] + t * t * tip[0], y = q * q * a[1] + 2 * q * t * by[1] + t * t * tip[1]
    const dx = 2 * q * (by[0] - a[0]) + 2 * t * (tip[0] - by[0]), dy = 2 * q * (by[1] - a[1]) + 2 * t * (tip[1] - by[1]), l = Math.hypot(dx, dy) || 1, half = wide * Math.min(1, t * 3.2) * Math.sqrt(Math.min(1, (1 - t) * 2.2)), c = t > 0.68 ? end : r
    for (let o = -half; o <= half; o += 0.4) {
      const barb = (((i / 3 + Math.abs(o) * 0.9) % 4) + 4) % 4
      if (barb < 1.7 && Math.abs(o) > half - 1.2 && t > 0.15 && t < 0.92) continue
      p.set(x - (dy / l) * o * d, y + (dx / l) * o * d, c[barb < 1 ? 1 : o > 0 ? 2 : 3])
    }
    rib.push([x, y])
  }
  for (const [x, y] of rib.slice(0, -4)) p.set(x, y, r[4])
}

/** A hat with its brim turned up to three corners, set low, and two plumes that lean out over the side of it. */
function cocked(k: Kit) {
  const { p, s } = k, { hx, side, back, turn } = s, hy = s.hy + 1, cx = hx + 8, d = side || back ? -1 : 1, m = cx + (back ? 0 : turn)
  quill(p, [cx + 2 * d, hy - 2], [cx + 8 * d, hy - 9], [cx + 19 * d, hy + 1], 2.6, TEAL, TEAL); quill(p, [cx + d, hy - 3], [cx + 7 * d, hy - 17], [cx + 19 * d, hy - 6], 3, PLUM, PLUM)
  p.poly([[cx - 8, hy + 1], [cx - 6.5, hy - 5], [cx - 3, hy - 7], [cx + 3, hy - 7], [cx + 6.5, hy - 5], [cx + 8, hy + 1]], globe(SILK, cx, hy - 2, 9, 8))
  // The brim: up at both ends and low over the brow; from behind it stands higher in the middle.
  const top = (u: number) => { const t = Math.abs(side ? (u < 0 ? u / 13 : u / 15) : (u - (back ? 0 : turn * 0.5)) / 14.5); return Math.round(hy - (back ? 2.5 : side ? 0.5 : 0) - (back ? 3.5 : 5.5) * t ** 1.7) }, low = (u: number) => Math.round(hy + (back ? 2 : 3) - 6.5 * Math.abs(u / 14.5) ** 1.8 + (back || side ? 0 : 1 - Math.min(1, Math.abs(u - turn) / 5)))
  for (let u = -14; u < 14 + (side ? 1 : 0); u++) { const a = top(u + 0.5), b = Math.max(a + 2, low(u + 0.5)); for (let y = a; y < b; y++) p.set(cx + u, y, y === a ? SILVER[u < -4 ? 4 : u < 6 ? 3 : 2] : SILK[y === b - 1 ? 0 : u < -7 ? 3 : u < 4 ? 2 : 1]) }
  if (!back) { const x = side ? cx + 3 : m - 1; p.stamp(x - 1, hy - 1, ['.g.', 'gtg', '.g.'], { g: GOLD[3], t: TEAL[4] }) } else p.rect(cx - 1, hy - 1, 2, 2, SILVER[3])
}

const mesmer = (c: Build): Build => ({
  ...c, hold: pendant,
  art: {
    behind(k) {
      const { p, s } = k, { cx, top, hip, foot, side, back } = s, up = s.step % 2, lift = s.aloft ? 5 : 0
      if (!back && !side) {
        // The lining of the coat's tails, and of a collar that stands up behind the jaw.
        for (const d of [-1, 1]) { about(p, cx, 0, d, [[2, hip - 2], [7, hip - 2], [13 + s.swing * d, foot - 5 - lift], [10, foot - 1 - lift], [6, foot - 5 - lift]], (x, y) => TEAL[(x * 2 + y) % 7 === 0 ? 0 : d < 0 ? 2 : 1]); about(p, cx + s.turn * 0.5, 0, d, [[3, top + 2], [7, top - 3], [11.5, top - 7], [10.5, top + 3]], TEAL[d < 0 ? 2 : 1]) }
      }
      for (const [x, y, z] of side ? [[-14, -4, 2.8], [-17, 6, 2], [-12, -14, 2.2]] : [[-18, -4, 2.8], [18, -6, 2.8], [-20, 5, 1.8], [20, 4, 2]]) shard(p, cx + x, top + y - (x % 4 ? up : -up), z)
    },
    leg(k, l) { legged(k, l, HOSE, k.t.boots, { up: 0.72, cuff: LILAC }) },
    skirt(k) {
      const { p, s } = k, { cx, hip, foot, side, back, swing } = s, lift = s.aloft ? 6 : 0, end = foot - 2 - lift, fold = drape(SILK, () => cx - 11, () => cx + 11, 0)
      const edge = (pts: readonly Pt[], d = 1) => pts.slice(1).forEach((b, i) => p.line(cx + pts[i][0] * d, pts[i][1], cx + b[0] * d, b[1], TEAL[i ? 2 : 3]))
      if (back) {
        // Two tails, the lining between them, and a sash with its ends.
        p.poly([[cx - 2, hip], [cx + 2, hip], [cx + 5 + swing, end - 6], [cx - 5 + swing, end - 6]], (x, y) => TEAL[x < cx ? 1 : y % 3 ? 0 : 1])
        for (const d of [-1, 1]) { about(p, cx, 0, d, [[0, hip - 4], [6.5, hip - 3], [11 + swing * d, end - 6], [8 + swing * d, end], [3 + swing * d, end - 5]], fold); edge([[11 + swing * d, end - 6], [8 + swing * d, end], [3 + swing * d, end - 5], [0.5, hip]], d) }
        return
      }
      if (side) { const t = swing ? 2 : 0; p.poly([[cx - 5, hip - 3], [cx + 1, hip - 2], [cx, hip + 5], [cx - 6 - t, end], [cx - 12 - t - lift, end - 3], [cx - 7, hip + 3]], fold); edge([[-12 - t - lift, end - 3], [-6 - t, end], [0, hip + 5]]); skirted(k, SILK, { long: 0.3, flare: 0.6, hem: TEAL, deep: 1 }); return }
      skirted(k, SILK, { long: 0.42, flare: 2.4, hem: TEAL, deep: 1, slit: true })
    },
    trunk(k) {
      const { p, s } = k, { cx, top, hip, side, back } = s, m = side ? cx + 4 : cx + s.turn
      band(k, top, hip, clothed(k, SILK))
      if (back) { p.line(cx, top + 1, cx, hip, SILK[0]); for (const d of [-1, 1]) { p.line(cx + d * 5, top + 2, cx + d * 2, hip - 3, SILK[d < 0 ? 4 : 3]); p.rect(cx + d * 2 - (d < 0 ? 1 : 0), hip - 1, 2, 2, SILVER[4]) } shard(p, cx, top + 6, 2.2); band(k, hip - 3, hip - 1, tube(LILAC, cx - 7, 14)); return }
      // A waistcoat of violet, lapels with an edge of teal, and a cravat with a stone.
      p.poly([[m - 4, top], [m + 4, top], [m + 2.6, hip], [m - 2.6, hip]], (x, y) => PLUM[(x + y) % 4 === 0 ? 3 : x < m ? 2 : 1]); for (const d of side ? [-1] : [-1, 1]) { p.line(m + d * 5, top, m + d * 2.6, hip - 3, TEAL[d < 0 ? 4 : 2]); p.line(m + d * 6, top + 1, m + d * 3.6, hip - 4, SILK[d < 0 ? 4 : 3]) }
      for (const y of [top + 7, top + 9]) p.set(m, y, SILVER[4])
      p.poly([[m - 2.6, top], [m + 2.6, top], [m + 1.8, top + 6], [m - 1.8, top + 6]], (x, y) => PORCELAIN[(x + y) % 3 ? 3 : 1]); gem(k, m - 1, top + 1, '#40d8d8')
      belt(k, LILAC, SILVER)
    },
    arm(k, a) { sleeved(k, a, SILK, { cuff: TEAL, hand: PORCELAIN, w: 4.8 }) },
    mantle(k) {
      const { p, s } = k, { cx, top, side, back } = s
      // Glass on the shoulders, as sharp as it is bright.
      shoulders(k, (x, y, out) => { if (out) about(p, x, y, out, [[-4, 1], [-3, -3], [1, -4], [6.5, -6], [4.5, -1], [2, 2]], (u, v) => { const o = (u + 0.5 - x) * out, e = v + 0.5 - y; return o > 3.4 ? GLASS : e < -2.4 ? WHITE : o + e < -2.4 ? TEAL[1] : o + e < 0 ? TEAL[2] : TEAL[3] }); else p.poly([[x - 7, y - 6], [x - 1, y - 4], [x + 4, y - 3], [x + 3, y + 2], [x - 3, y + 2]], (u, v) => (v < y - 3 ? GLASS : u > x + 1 ? TEAL[1] : u > x - 2 ? TEAL[2] : TEAL[3])) })
      if (side) { p.poly([[cx - 8, top - 6], [cx + 1, top - 1], [cx + 5, top + 1], [cx + 2, top + 3], [cx - 6, top + 2]], SILK[2]); p.line(cx - 8, top - 6, cx + 4, top, TEAL[3]) }
      if (back) { p.poly([[cx - 10.5, top - 6], [cx - 5, top - 3], [cx + 5, top - 3], [cx + (s.half ? 8 : 10.5), top - 6], [cx + 7, top + 3], [cx - 7, top + 3]], drape(SILK, () => cx - 9, () => cx + 9, 0)) }
    },
    head(k) {
      const { p, s, t } = k, { hx, hy, side, back, half, turn } = s, h = t.hair
      // A tail of hair, tied with a ribbon.
      if (side) { limb(p, [hx + 1, hy + 9], [hx - 4 - Math.abs(s.swing), hy + 18], 4.4, 1.6, h, false); p.rect(hx - 1, hy + 9, 2, 3, LILAC[3]) }
      plain.head(k)
      if (back) { limb(p, [hx + 7.5, hy + 13], [hx + 7.5 + s.swing, hy + 24], 5, 1.8, h); p.stamp(hx + 4, hy + 13, ['ll...mm', '.llmmm.', '.m.d.d.', 'm.....d'], { l: LILAC[4], m: LILAC[2], d: LILAC[1] }); p.line(hx + 3, hy - 1, hx + 2, hy + 8, h[4]) }
      cocked(k)
      if (back) return
      const x = side ? hx : hx + turn, u = side ? hx + 14 : x + 7
      // Hair to a point.
      if (!side) { p.rect(u - 1, hy + 4, 4, 1, h[2]); p.rect(u, hy + 5, 2, 1, h[1]) }
      // The mask has a nose like a beak, and slits for eyes that shine.
      const inks = { s: SILVER[4], m: SILK[1], d: SILK[0], l: SILK[3], n: SILK[4] }, eyes = { k: INK, e: s.sore ? SILK[2] : hex('#4fe6f0'), w: s.sore ? SILK[2] : hex('#e8ffff') }, g = t.skin
      p.part = PART.face
      if (side) {
        p.stamp(hx + 6, hy + 4, ['.....s.....', '....ssss...', 'mmmssmmmss.', 'mmmmmmmmmls', '...mmmmmmlnd', '...mmmmmmmlnd', '....dmmm.mlnd', '......d...mld', '...........md'], inks)
        p.rect(hx + 10, hy + 12, 1, 2, g[1]); p.rect(hx + 11, hy + 13, 5, 1, g[0]); p.set(hx + 10, hy + 12, g[0]); p.set(hx + 14, hy + 15, g[0])
      } else {
        const rows = ['s..............s', 'ss............ss', 'mmss..s..s..ssmm', 'mmmmsssllsssmmmm', 'dmmmmmmllmmmmmmd', 'dmmmmmmlnmmmmmmd', '.dmmmm.lnd.mmmd.', '..ddd..mnd..dd..', '........d.......'].map(r => r.slice(0, 16 - turn))
        p.stamp(x, hy + 4, rows, inks); if (half) p.rect(hx + 1, hy + 7, 2, 2, SILK[1])
        // Hollow cheeks, and half a smile.
        p.rect(x + 2, hy + 12, 10, 3, (u, v) => (v === hy + 14 && (u < x + 3) ? null : g[2])); p.rect(x + 2, hy + 12, 2, 2, g[1]); p.set(x + 4, hy + 13, g[1]); p.set(x + 1, hy + 11, g[1]); p.rect(hx + 13, hy + 12, 1, 2, g[1]); p.set(hx + 12, hy + 14, g[1]); p.rect(x + 5, hy + 13, 5, 1, SMIRK); p.set(x + 10, hy + 12, SMIRK); p.set(x + 11, hy + 11, g[0]); p.rect(x + 8, hy + 13, 2, 1, WHITE); p.rect(x + 8, hy + 14, 2, 1, SMIRK); p.rect(x + 6, hy + 14, 3, 1, g[1])
      }
      p.part = PART.eye
      if (side) p.stamp(hx + 10, hy + 7, ['kk...', 'kkkkk', '.kewk'], eyes); else { p.stamp(x + 2, hy + 7, ['kk...', 'kkkk.', '.wek.'], eyes); p.stamp(x + 9, hy + 7, ['...kk', '.kkkk', '.kew.'].map(r => r.slice(0, half ? 4 : 5)), eyes) }
      p.part = PART.rest
    },
  },
})

/** The train of her gown: a peacock's, with an eye at the end of every feather. */
function train(k: Kit, wide: number) {
  const { p, s } = k, { cx, hip, foot, side, swing } = s, end = foot - (s.aloft ? 6 : 1), from = hip - 1
  if (side) { p.poly([[cx - 4, from], [cx, from], [cx - 3, end - 2], [cx - 14, end], [cx - 9, end - 6]], drape(TEAL, y => cx - 4 - (y - from) * 0.8, () => cx - 1, from, true)); for (const [u, v] of [[-11, -1.5], [-6.5, -2], [-8, -6]]) eyelet(p, cx + u, end + v); return }
  p.poly([[cx - 4, from], [cx + 4, from], [cx + wide + swing, end - 4], [cx + wide - 2 + swing, end], [cx - wide + 2 + swing, end], [cx - wide + swing, end - 4]], drape(TEAL, y => cx - 4 - ((y - from) * (wide - 4)) / (end - from), y => cx + 4 + ((y - from) * (wide - 4)) / (end - from), from, true))
}
const GLOVE = ramp(hex('#4a3a9a'))
const eyelet = (p: Pen, x: number, y: number) => { x = Math.round(x); y = Math.round(y); p.rect(x - 1, y - 1, 3, 3, GOLD[3]); p.set(x - 1, y + 1, TEAL[4]); p.set(x + 1, y + 1, TEAL[4]); p.rect(x, y - 1, 1, 2, PLUM[0]) }

const enchantress = (c: Build): Build => ({
  ...c, hold: pendant, also: handglass,
  art: {
    behind(k) {
      const { p, s } = k, { cx, top, side, back, foot } = s, up = s.step % 2
      if (!back) { train(k, 13); if (!side) for (const d of [-1, 1]) eyelet(p, cx + d * 11 + s.swing, foot - 4 - (s.aloft ? 6 : 0)) }
      if (!s.looks) turned(k, () => { fan(k); if (!back) hang(k, side ? 9 : 8, 3, 1.2) })
      for (const [x, y, z] of side ? [[-16, -2, 2.2], [-15, -12, 1.8]] : [[-17, -6, 2.4], [18, -4, 2.2], [19, -14, 1.6]]) shard(p, cx + x, top + y - (x % 2 ? up : -up), z)
    },
    leg(k, l) { legged(k, l, SILK, k.t.boots, { up: 1, cuff: LILAC }) },
    skirt(k) {
      const { p, s } = k, { cx, hip, foot, back, swing } = s
      skirted(k, GOWN, { long: 0.9, flare: 1.8, hem: TEAL, deep: 1, from: hip - 3 })
      // One leg comes through a slit, in a boot to the knee.
      if (!back) { const l = s.legs.find(l => l.near)!; const thigh: Pt = [l.hip[0] * 0.6 + l.knee[0] * 0.4, l.hip[1] * 0.6 + l.knee[1] * 0.4]; if (!s.sat) legged(k, { ...l, hip: thigh }, k.t.skin, k.t.boots, { up: 0.72, w: 4.6, cuff: LILAC }); band(k, hip - 3, hip + 2, clothed(k, GOWN)) }
      else { train(k, 10); const end = foot - (s.aloft ? 6 : 1); for (const [u, v] of [[-7, -3], [0, -2], [7, -3], [-4, -7], [4, -7]]) eyelet(p, cx + u + swing, end + v) }
    },
    trunk(k) {
      const { p, s } = k, { cx, top, hip, side, back, turn } = s, m = side ? cx + 4 : cx + turn, skin = k.t.skin
      band(k, top, hip, clothed(k, GOWN))
      if (back) { band(k, top, top + 5, (x, y) => skin[y > top + 3 ? 1 : x < cx + 3 ? 2 : 1]); for (let y = top + 6; y < hip - 3; y++) p.set(cx + (y % 2 ? -1 : 1), y, SILVER[4]) }
      else {
        // Bare shoulders, a neckline like the top of a heart, and a bodice with bones of silver.
        band(k, top, top + 3, (x, y) => skin[y === top || x > cx + 5 ? 1 : 2]); if (!side) { p.poly([[m - 1.6, top + 2], [m + 1.6, top + 2], [m, top + 5]], skin[1]); p.rect(m - 5, top + 3, 4, 1, SILVER[4]); p.rect(m + 1, top + 3, 4, 1, SILVER[3]); p.line(m - 4, top + 7, m - 3, hip - 4, GOWN[4]); p.line(m + 3, top + 7, m + 2, hip - 4, GOWN[3]) } else p.rect(cx + 1, top + 3, 5, 1, SILVER[4])
        p.set(m - (side ? 1 : 0), top + 4, SILVER[4]); p.rect(m - (side ? 3 : 3), top - 1, side ? 4 : 6, 1, LILAC[2])
      }
      belt(k, TEAL, SILVER, hip - 4)
    },
    arm(k, a) { const far = !a.near && (k.s.side || k.s.half), g = far ? dim(GLOVE) : GLOVE, at = (n: number): Pt => [a.elbow[0] + (a.hand[0] - a.elbow[0]) * n, a.elbow[1] + (a.hand[1] - a.elbow[1]) * n]; sleeved(k, a, k.t.skin, { hand: GLOVE, w: 3.6 }); limb(k.p, at(0.15), at(0.3), 4.2, 4, far ? dim(LILAC) : LILAC); limb(k.p, at(0.35), at(1), 3.8, 3.4, g, false); limb(k.p, a.hand, at(1.02), 4.2, 4.2, g, false) },
    mantle(k) {
      const { p } = k
      shoulders(k, (x, y, out) => { const o = out * 1.2; p.ellipse(x + o, y + 0.5, 3.4, 2.2, globe(TEAL, x + o, y + 0.5, 3.4, 2.2)); p.rect(x + o - 2, y - 1, 3, 1, TEAL[4]) })
    },
    head(k) {
      const { p, s, f, t } = k, { hx, hy, side, back, half, turn } = s, x = hx + turn
      plain.head(k)
      // Parted hair in great waves, and all of the one side drawn before the shoulder.
      cap(k, CUTS.parted, t.hair, 1)
      if (back) shawl(k, 9, 2, 1.2); else if (side) p.poly([[hx - 1, hy + 5], [hx + 6, hy + 8], [hx + 6, hy + 15], [hx + 3, hy + 22], [hx - 1, hy + 24], [hx - 4, hy + 17]], fall(t.hair, hx - 4, 11, 1.2)); else { curtains({ ...k, s: { ...s, half: true } }, 8, 3, 1); if (!half) p.poly([[hx + 13.5, hy + 8], [hx + 17.5, hy + 8], [hx + 18, hy + 17], [hx + 16, hy + 23], [hx + 13, hy + 25], [hx + 13.5, hy + 19]], fall(t.hair, hx + 13, 5, 1)) }
      if (back) { fan(k); p.rect(hx + 3, hy + 4, half ? 9 : 10, 2, bright(SILVER)[3]); gem(k, hx + (half ? 6 : 7), hy + 4, '#40d8d8'); return }
      const inks = { s: SILVER[4], m: TEAL[2], d: TEAL[1], l: TEAL[3], g: GOLD[3] }, shut = s.sore
      p.part = PART.face
      if (side) p.stamp(hx + 7, hy + 4, ['s.......', 'lss..ss.', '.llssmm.', '..mmmmm.', '..mmmmm.', '..mmmmm.', '...dddm.'], inks)
      else p.stamp(x, hy + 4, ['s..............s', 'lss..........ssl', '.llss..gg..ssll.', '.lmmmssggssmmmd.', '..mmmmm..mmmmmd.', '..mmmmm..mmmmmd.', '...ddd....ddd...'].map(r => r.slice(0, 16 - turn)), inks)
      p.part = PART.eye
      const e = { v: f.shade, k: INK, w: WHITE, i: f.eyes, o: hex('#1f4a6a') }
      const left = shut ? ['.....', '.....', 'kkkk.', '.....'] : ['kvvv.', 'kkkkk', '.woi.', '.wii.']
      if (side) p.stamp(hx + 10, hy + 7, left, e, true); else { p.stamp(x + 2, hy + 7, left, e); p.stamp(x + 9, hy + 7, left.map(r => (half ? r.slice(1) : r)), e, true) }
      p.part = PART.face; p.set(side ? hx + 12 : x + 11, hy + 12, INK); p.part = PART.rest
      // A small crown where the feathers meet, and drops of glass at the ears.
      if (side) { p.rect(hx + 5, hy + 1, 10, 1, SILVER[4]); gem(k, hx + 13, hy, '#40d8d8') } else { p.line(x + 1, hy + 2, x + 8, hy, SILVER[4]); p.line(x + 8, hy, hx + 14, hy + 2, SILVER[2]); gem(k, x + 7, hy - 1, '#40d8d8', 2, 3) }
      p.rect(side ? hx + 6 : hx - (turn ? -2 : 1), hy + 11, 1, 3, GLASS); if (!side && !half) p.rect(hx + 16, hy + 11, 1, 3, GLASS)
    },
  },
})
/** Feathers that stand up behind her head. */
function fan(k: Kit) {
  const { p, s } = k, { hx, hy, side, half } = s, cx = hx + 8
  if (side) { feather(p, [[cx - 4, hy + 3], [cx - 9, hy - 2], [cx - 14, hy - 4]], TEAL, 3); feather(p, [[cx - 2, hy + 1], [cx - 5, hy - 6], [cx - 10, hy - 10]], TEAL, 3); feather(p, [[cx, hy], [cx - 1, hy - 6], [cx - 3, hy - 12]], TEAL, 3.2); return }
  for (const [u, v] of [[-11, -7], [11, -7], [-6, -11], [6, -11], [0, -13]]) feather(p, [[cx + u * 0.25, hy + 2], [cx + u * 0.6, hy + v * 0.55], [cx + u * (half ? 0.85 : 1), hy + v]], TEAL, 3)
}

export const BLUE: [Calling, Calling] = [
  {
    name: 'Archmage', line: 'Knows how it ends, and has gone back to check the footnotes.',
    man: archmage(dress('#dca888', '#aab6ce', '#2f6cc4', '#cfe0f4', '#24407d', 'folk', { locks: 'long', old: true, face: { eyes: hex('#2f7ad0'), mouth: 'calm', brow: 'none', lined: false, jaw: 'round' } })),
    woman: starreader(dress('#a06a48', '#3c3a86', '#2f6cc4', '#cfe0f4', '#24407d', 'folk', { sex: 'f', locks: 'curly', lips: hex('#b04a5a'), face: { eyes: hex('#58c8f0'), brow: 'arch', brows: hex('#2a2348'), mouth: 'smile' } })),
  },
  {
    name: 'Mesmer', line: 'Look here. No, here. There, now whose card is it?',
    man: mesmer(dress('#c9b2a4', '#20223a', '#362d78', '#9a7ae0', '#5a5488', 'folk', { locks: 'swept', boots: hex('#3a3568'), face: { eyes: hex('#4fe6f0'), brow: 'none', mouth: 'calm', jaw: 'gaunt', lids: 'narrow' } })),
    woman: enchantress(dress('#ecc4ac', '#8a3f9e', '#623096', '#9a7ae0', '#362d78', 'folk', { sex: 'f', locks: 'none', boots: hex('#2f2870'), lips: hex('#c8206a'), face: { eyes: hex('#4fd0f0'), brow: 'none', mouth: 'lips', lids: 'sultry', shade: hex('#b070e0') } })),
  },
]
