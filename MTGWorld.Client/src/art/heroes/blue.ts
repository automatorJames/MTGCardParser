import { hex, type RGB } from '../pixels.ts'
import { type Build, dress } from '../people/build.ts'
import { type Held, HIDE, knob, rod, WOOD } from '../people/held.ts'
import { band, belt, caped, clothed, legged, plain, skirted, sleeved, wizard } from '../people/parts.ts'
import { bright, globe, limb, metal, type Pen, PART, ramp, tube } from '../people/pen.ts'
import { type Calling, gem, INK, shoulders } from './kit.ts'

// Blue: the Archmage, who has read all of it, and the Mesmer, who would rather read you.

const ROBE = ramp(hex('#2f63b4')), UNDER = ramp(hex('#1f3f86')), PALE = ramp(hex('#cfe0f4')), SILVER = metal(hex('#b9c6da')), STAR = hex('#fff2b0'), ORB = ramp(hex('#4fc0ee'))
const star = (p: Pen, x: number, y: number, c: RGB = STAR) => { p.rect(x - 1, y, 3, 1, c); p.rect(x, y - 1, 1, 3, c) }

/** A staff that ends in two horns, and an orb that hangs between them by itself. */
const orbstaff: Held = {
  carry: 'pole', long: 27,
  paint(p, at, { tail, step }) {
    rod(p, at, -tail, 14, 2.2, WOOD); rod(p, at, -3, 3, 2.8, HIDE)
    for (const d of [-1, 1]) { limb(p, at(14), at(18, 4 * d), 2, 1.8, bright(SILVER), false); limb(p, at(18, 4 * d), at(22, 3 * d), 1.8, 0.8, bright(SILVER), false) }
    knob(p, at, 24 + (step % 2), 3.2, [ORB[0], ORB[1], ORB[2], ORB[3], [255, 255, 255]])
  },
}

const archmage = (c: Build): Build => ({
  ...c, hold: orbstaff,
  art: {
    skirt(k) {
      const { p, s } = k
      skirted(k, UNDER, { long: 0.96, flare: 5, hem: PALE, from: s.hip - 3 }); skirted(k, ROBE, { long: 0.62, flare: 3.6, hem: SILVER, deep: 1, from: s.hip - 3 })
      const y = s.hip + 3; if (s.side) star(p, s.cx, y); else { star(p, s.cx - 5 + s.turn, y); star(p, s.cx + 5, y - 1) } star(p, s.cx + 1, s.foot - 6 - (s.aloft ? 4 : 0), PALE[3])
    },
    trunk(k) {
      const { p, s } = k, x = s.side ? s.cx + 3 : s.cx + s.turn
      band(k, s.top, s.hip, clothed(k, ROBE))
      if (!s.back) p.rect(x - 2, s.top, s.side ? 3 : 4, s.hip - s.top, u => PALE[u < x ? 3 : 1])
      belt(k, SILVER, metal(hex('#e0b040')))
    },
    arm(k, a) {
      sleeved(k, a, ROBE, { w: 5.4 })
      // Sleeves that hang wide at the wrist.
      const { p } = k, [x, y] = [a.hand[0] * 0.75 + a.elbow[0] * 0.25, a.hand[1] * 0.75 + a.elbow[1] * 0.25]
      p.poly([[x - 3, y - 3], [x + 3, y - 3], [x + 4, y + 3], [x, y + 6], [x - 4, y + 3]], tube(ROBE, x - 3, 6)); p.rect(x - 4, y + 3, 8, 1, PALE[2]); limb(p, a.hand, [a.hand[0], a.hand[1] + 0.1], 4, 4, k.t.skin)
    },
    mantle(k) {
      const { p, s } = k, y = s.top, w = s.side ? 6 : s.sw + 2.5
      p.poly([[s.cx - w + 3, y], [s.cx + w - 3, y], [s.cx + w, y + 6], [s.cx + (s.back ? 0 : s.turn), y + 9], [s.cx - w, y + 6]], (u, v) => (v > y + 4 + (9 - 4) * (1 - Math.abs(u + 0.5 - s.cx) / w) - 1.6 ? PALE : ROBE)[u < s.cx - w * 0.5 ? 3 : u < s.cx + w * 0.4 ? 2 : 1])
      star(p, s.cx - (s.side ? 1 : 5), y + 4); if (!s.side) star(p, s.cx + 4, y + 4); if (!s.back) gem(k, s.side ? s.cx + 4 : s.cx - 1 + s.turn, y + 2, '#58d0f0')
    },
    head(k) {
      plain.head(k)
      const { p, s } = k, { hx, hy, turn } = s
      wizard(k, UNDER, SILVER); star(p, hx + 6, hy - 6); star(p, hx + 11 + turn, hy - 3, PALE[3])
    },
  },
})

const NIGHTSILK = ramp(hex('#2a2458')), TEAL = ramp(hex('#1f8f9c')), LILAC = ramp(hex('#8a6ad0')), GLASS = hex('#bff0ff'), PORCELAIN = ramp(hex('#e6e4f0'))

/** A disc of gold with a spiral on it, on a chain. */
const pendant: Held = {
  carry: 'low', long: 15,
  paint(p, at) {
    const g = metal(hex('#dcaa3c')); for (let i = 1; i < 8; i++) { const [x, y] = at(i); p.set(x, y, g[i % 2 ? 4 : 1]) }
    const [x, y] = at(11.5); p.ellipse(x, y, 4, 4, globe(g, x, y, 4, 4)); p.ellipse(x, y, 2.8, 2.8, (u, v) => { const a = Math.atan2(v + 0.5 - y, u + 0.5 - x), d = Math.hypot(u + 0.5 - x, v + 0.5 - y); return (Math.floor((a / Math.PI + d * 0.9) * 1) & 1) ? LILAC[1] : LILAC[4] })
  },
}

const mesmer = (c: Build): Build => ({
  ...c, hold: pendant,
  art: {
    behind(k) {
      const { p, s } = k
      if (!s.back) caped(k, NIGHTSILK, { long: 0.88, wide: 4, lining: TEAL }); plain.behind({ ...k, t: { ...k.t, cape: null } })
      // Slivers of mirror that keep to the air about the shoulders.
      for (const [x, y, z] of s.side ? [[-13, -4, 3], [-15, 6, 2.4], [-10, -13, 2.4]] : [[-16, -6, 3], [16, -8, 3], [-15, -17, 2.2], [15, -19, 2.4]]) { const u = s.cx + x, v = s.top + y - (s.step % 2); p.poly([[u, v - z * 1.7], [u + z, v], [u, v + z * 1.7], [u - z, v]], (a, b) => (a + b < u + v - 1 ? [255, 255, 255] : a < u + 1 ? GLASS : TEAL[3])) }
    },
    leg(k, l) { legged(k, l, NIGHTSILK, k.t.boots, { up: k.c.sex === 'f' ? 1 : 0.7, cuff: TEAL }) },
    skirt(k) { const she = k.c.sex === 'f'; skirted(k, NIGHTSILK, { long: she ? 0.85 : 0.6, flare: 1.8, hem: TEAL, deep: 1, slit: true }) },
    trunk(k) {
      const { p, s } = k, m = s.side ? s.cx + 3 : s.cx + s.turn
      band(k, s.top, s.hip, clothed(k, NIGHTSILK))
      if (!s.back) { p.poly([[m - 3, s.top], [m + 3, s.top], [m, s.top + 9]], TEAL[2]); p.poly([[m - 1.5, s.top], [m + 1.5, s.top], [m, s.top + 4]], k.t.skin[1]) }
      belt(k, LILAC, SILVER)
    },
    arm(k, a) { sleeved(k, a, NIGHTSILK, { cuff: TEAL, hand: PORCELAIN, w: k.c.sex === 'f' ? 3.8 : 4.8 }) },
    mantle(k) { const { s } = k; if (s.back) caped(k, NIGHTSILK, { long: 0.88, wide: 3, hem: TEAL }); shoulders(k, (x, y, out) => k.p.poly([[x - 4, y + 1], [x + out * 2, y - 3], [x + 4, y + 1], [x + out, y + 4]], (u, v) => (u + v < x + y - 1 ? GLASS : u < x + 1 ? TEAL[3] : TEAL[1]))) },
    head(k) {
      plain.head(k)
      const { p, s, f, t } = k, { hx, hy, side, back, half, turn } = s
      // Two long plumes sweep back from the mask.
      for (const [i, r] of [TEAL, LILAC].entries()) { const x = side ? hx + 7 : back ? hx + 4 + i * 8 : hx + 14 + turn * 0.5, d = side ? -1 : back ? (i ? 1 : -1) : 1; limb(p, [x, hy + 4], [x + d * (3 + i * 2), hy - 5], 2.4, 3.4, r, false); limb(p, [x + d * (3 + i * 2), hy - 5], [x + d * (8 + i), hy - 9 + i * 4], 3.4, 1, r, false) }
      if (back) return
      p.part = PART.face
      const a = side ? hx + 9 : hx + 1 + turn, w = side ? 7 : half ? 13 : 14
      // A half mask of dark silk with a silver edge that rises to a point at the temple.
      p.rect(a, hy + 6, w, 5, LILAC[1]); p.rect(a, hy + 6, w, 1, SILVER[4]); p.rect(a + 1, hy + 11, w - 2, 1, LILAC[0]); p.rect(a + w - 1, hy + 4, 1, 3, SILVER[4]); if (!side) p.rect(a, hy + 4, 1, 3, SILVER[3])
      if (!side) p.rect(hx + 7 + turn, hy + 10, 2, 2, t.skin[2])
      p.part = PART.eye
      for (const x of side ? [hx + 11] : [hx + 3 + turn, hx + 10 + turn]) { const n = half && x > hx + 10 ? 2 : 3; p.rect(x, hy + 7, n, 1, INK); p.rect(x, hy + 8, n, 2, s.sore ? LILAC[0] : [240, 250, 255]); if (!s.sore) p.rect(x + (side ? 1 : x > hx + 8 ? 0 : 1), hy + 8, n === 2 ? 1 : 2, 2, (_, v) => (v === hy + 8 ? INK : f.eyes)) }
      p.part = PART.rest
    },
  },
})

export const BLUE: [Calling, Calling] = [
  {
    name: 'Archmage', line: 'Knows how it ends, and has gone back to check the footnotes.',
    man: archmage(dress('#d9a884', '#dfe4ee', '#2f63b4', '#cfe0f4', '#24407d', 'folk', { locks: 'long', beard: true, old: true, face: { eyes: hex('#3f8ad0'), mouth: 'smile', brow: 'bushy', lined: false } })),
    woman: archmage(dress('#a87450', '#4a5a8c', '#2f63b4', '#cfe0f4', '#24407d', 'folk', { sex: 'f', locks: 'waves', lips: hex('#9a4a4a'), face: { eyes: hex('#58c0e8'), brow: 'arch', mouth: 'smile' } })),
  },
  {
    name: 'Mesmer', line: 'Look here. No, here. There, now whose card is it?',
    man: mesmer(dress('#cfb0a4', '#1c2036', '#2a2458', '#8a6ad0', '#2a2458', 'folk', { locks: 'swept', boots: hex('#1a1830'), face: { eyes: hex('#8ff0ff'), brow: 'none', mouth: 'smirk', jaw: 'gaunt', lids: 'narrow' } })),
    woman: mesmer(dress('#e0bcae', '#4a2f8a', '#2a2458', '#8a6ad0', '#2a2458', 'folk', { sex: 'f', locks: 'waves', boots: hex('#1a1830'), lips: hex('#a02a80'), face: { eyes: hex('#8ff0ff'), brow: 'none', mouth: 'lips', lids: 'sultry' } })),
  },
]
