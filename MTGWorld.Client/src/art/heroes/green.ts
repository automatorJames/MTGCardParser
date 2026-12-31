import { hex, mix } from '../pixels.ts'
import { type Build, dress } from '../people/build.ts'
import { curtains, fall, hang, shawl } from '../people/hair.ts'
import { type Along, type Held, HIDE, rod, shape } from '../people/held.ts'
import { band, belt, caped, clothed, type Kit, legged, plain, skirted, sleeved } from '../people/parts.ts'
import { along, bright, dim, globe, limb, metal, PART, type Pen, type Pt, type Ramp, ramp, tube } from '../people/pen.ts'
import { CX } from '../people/stance.ts'
import { type Calling, gem, INK, shoulders, spike } from './kit.ts'

// Green: the Warden, whom the forest asks before it does anything rash, and the Hexer, whom it doesn't talk about.

const LEAF = ramp(hex('#45a848')), FERN = ramp(hex('#2c7a44')), CLOAK = ramp(hex('#1f5c40')), RUSSET = ramp(hex('#b4552a')), BARK = ramp(hex('#6e4628')), YEW = ramp(hex('#a8682e'))
const GOLD = metal(hex('#d8a83a')), ANTLER = ramp(hex('#e4d2aa')), LINEN = ramp(hex('#e9dcb4')), PETAL = hex('#fff6ea'), STRING = hex('#f4efdc')

/** One leaf from its stem to its tip, one half in the light, with a rib; what it lies over gets a dark edge. */
function leaf(p: Pen, a: Pt, b: Pt, wide: number, r: Ramp, rib = r[1]) {
  const n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n, at = along(a[0], a[1], u, v), lit = v - u >= 0 ? 1 : -1
  const round = (w: number, more = 0) => [at(-more), at(n * 0.22, w * 0.8), at(n * 0.5, w), at(n * 0.8, w * 0.55), at(n + more), at(n * 0.8, -w * 0.55), at(n * 0.5, -w), at(n * 0.22, -w * 0.8)]
  p.poly(round(wide + 0.9, 0.9), (x, y) => (p.over(x, y) ? r[0] : null))
  p.poly(round(wide), (x, y) => { const d = ((x + 0.5 - a[0]) * -v + (y + 0.5 - a[1]) * u) * lit; return Math.abs(d) < 0.5 ? rib : d > wide * 0.62 && wide > 3 ? r[4] : d > 0 ? r[3] : d > -wide * 0.55 ? r[2] : r[1] })
}
/** The breastplate of the Warden: one great leaf, broad at the shoulders and pointed at the belt, with a rib of gold. */
function breast(p: Pen, m: number, top: number, end: number) {
  const half = (y: number) => { const t = (y + 0.5 - top) / (end - top); return t < 0.3 ? 5 + t * 5 : 6.5 * Math.sqrt(Math.max(0, 1 - (t - 0.3) / 0.72)) }
  for (let y = top; y < end; y++) { const w = Math.round(half(y)); for (let x = m - w - 1; x < m + w + 1; x++) { const d = x < m ? m - x - 1 : x - m, vein = (y - top + 12 - d) % 4 === 0; p.set(x, y, d >= w ? CLOAK[1] : d === 0 && x < m ? GOLD[3] : d === 0 ? GOLD[1] : LEAF[(x < m ? 3 : 2) - (vein ? 1 : 0) + (x < m && d === w - 1 ? 1 : 0)]) } }
}
/** A small flower with five petals. */
const blossom = (p: Pen, x: number, y: number, c = PETAL, heart = GOLD[3]) => { p.rect(x - 1, y, 3, 1, c); p.rect(x, y - 1, 1, 3, c); p.set(x, y, heart); p.set(x + 1, y + 1, mix(c, INK, 0.25)) }

/** A long bow of living wood, bent back at its ends, with a leaf or two still on it. */
const longbow: Held = {
  carry: 'bow', long: 17,
  paint(p, at, { flip }) {
    const f = flip, arc: Pt[] = [[18.5, -0.2], [17, -1.4], [14, 0], [9, 2.8], [3, 3.6], [0, 1.8], [-3, 3.6], [-9, 2.8], [-14, 0], [-17, -1.4], [-18.5, -0.2]].map(([u, v]) => [u, v * f])
    p.line(...at(16.5, -1.2 * f), ...at(-16.5, -1.2 * f), STRING)
    arc.slice(1).forEach((b, i) => limb(p, at(...arc[i]), at(...b), i < 1 || i > 8 ? 1.6 : 2.4, i < 1 || i > 8 ? 1.6 : 2.4, YEW, false))
    for (const u of [16.6, -16.6]) limb(p, at(u, -0.8 * f), at(u, -2.2 * f), 1.8, 1.8, GOLD, false)
    rod(p, at, -3, 3, 3, BARK, 2 * f); for (const u of [-3.4, 3.4]) limb(p, at(u, 2.6 * f), at(u, 3.4 * f), 1.4, 1.4, GOLD, false)
    for (const u of [11, -11]) shape(p, at, [[u - 1.6, 2.4 * f], [u + Math.sign(u) * 2, 5.8 * f], [u + 2, 2 * f]], LEAF[3])
  },
}

/** Three arrows in a quiver at the back: from where it hangs to its mouth. */
function quiver(p: Pen, a: Pt, b: Pt) {
  const u = Math.sign(b[0] - a[0])
  for (const [d, h, c] of [[-3, 5, RUSSET[3]], [0, 7, PETAL], [3, 5, GOLD[3]]] as const) { p.line(b[0] + d * 0.6, b[1], b[0] + d + u, b[1] - h, ANTLER[1]); p.rect(b[0] + d + u - 1, b[1] - h, 2, 4, c); p.set(b[0] + d + u, b[1] - h + 3, mix(c, INK, 0.3)) }
  limb(p, a, b, 5, 6, BARK); const band = (t: number): Pt => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]; const [x, y] = band(0.2), n = Math.hypot(b[0] - a[0], b[1] - a[1]), v = [(a[1] - b[1]) / n, (b[0] - a[0]) / n]; p.line(x - v[0] * 2, y - v[1] * 2, x + v[0] * 2, y + v[1] * 2, GOLD[2]); limb(p, [b[0] - 2.4, b[1]], [b[0] + 2.4, b[1]], 1.8, 1.8, GOLD, false)
}

const warden = (c: Build): Build => ({
  ...c, hold: longbow,
  art: {
    behind(k) {
      const { s, p, c } = k, she = c.sex === 'f'
      if (s.back) return
      caped(k, s.side ? CLOAK : RUSSET, { long: she ? 0.96 : 0.86, wide: she ? 5 : 4.5, lining: RUSSET, hem: GOLD })
      if (!she) { if (s.side) quiver(p, [s.cx - 4, s.top + 12], [s.cx - 9, s.top]); else quiver(p, [s.cx + 4, s.top + 9], [s.cx + 11, s.top - 5]) }
      if (she) plain.behind({ ...k, t: { ...k.t, cape: null } }); else hang(k, 5, 0)
    },
    leg(k, l) { legged(k, l, ramp(hex('#a58a58')), BARK, { up: k.c.sex === 'f' ? 1.05 : 0.8, cuff: GOLD }) },
    skirt(k) {
      const { s, p, c } = k, she = c.sex === 'f', m = s.cx + s.turn, up = s.aloft || s.sat ? 2 : 0
      if (she) skirted(k, LINEN, { long: 0.8, flare: 2.4, hem: GOLD, deep: 1, from: s.hip - 3 }); else skirted(k, FERN, { long: 0.5, flare: 1.8 })
      if (s.back) return
      const long = (she ? 9 : 6) - up
      for (const x of s.side ? [-3.5, 3] : [-6, 6, 0]) leaf(p, [(s.side ? s.cx : m) + x * 0.8, s.hip - 2], [(s.side ? s.cx : m) + x * 1.2, s.hip + long - Math.abs(x) * 0.3], 3.4, x < 0 || x > 3 ? FERN : LEAF)
    },
    trunk(k) {
      const { s, p, c, t } = k, { cx, top, hip, side, back, turn } = s, m = cx + turn
      band(k, top, hip, clothed(k, c.sex === 'f' ? LEAF : FERN))
      if (c.sex === 'f') {
        // Bare shoulders, and a bodice of two leaves that open upward.
        if (!back) {
          band(k, top, top + 5, (x, y) => { const d = Math.abs(x + 0.5 - m); return side ? (x > cx && y < top + 3 ? t.skin[y === top ? 1 : 2] : null) : y < top + 2 + (d < 1.2 ? 2 : d < 4.5 ? 0 : 1) ? t.skin[y === top ? 1 : x > m + 4 ? 1 : 2] : null })
          // Its edge is gold, and a rib of it runs down the middle.
          if (!side) { for (const d of [-1, 1]) p.line(m + (d < 0 ? -1 : 0), top + 4, m + (d < 0 ? -4 : 3), top + 2, GOLD[d < 0 ? 4 : 2]); for (const d of [-1, 1]) p.line(m + (d < 0 ? -2 : 1), top + 7, m + (d < 0 ? -4 : 3), top + 6, LEAF[1]) }
        }
        band(k, hip - 4, hip - 2, tube(bright(GOLD), cx - 6, 12)); if (!back) gem(k, side ? cx + 3 : m - 1, hip - 4, '#e8542a')
        return
      }
      if (!back) {
        // Mail of three great leaves, laid over the chest.
        if (side) leaf(p, [cx, top - 1], [cx + 2, hip], 4.4, LEAF, LEAF[4])
        else { for (const d of [1, -1]) leaf(p, [m + d * 7, top], [m + d * 3, hip], 4, FERN); breast(p, m, top, hip - 1) }
      }
      belt(k, BARK, GOLD)
    },
    arm(k, a) { if (k.c.sex === 'f') sleeved(k, a, k.t.skin, { fore: BARK, cuff: GOLD, w: 3.6 }); else sleeved(k, a, LINEN, { fore: BARK, cuff: GOLD }) },
    mantle(k) {
      const { s, p, c } = k, she = c.sex === 'f'
      if (s.back) { caped(k, CLOAK, { long: she ? 0.96 : 0.86, wide: she ? 3.5 : 3, hem: GOLD }); if (!she) quiver(p, [s.cx + 3, s.top + 13], [s.cx - (s.half ? 8 : 10), s.top - 4]) }
      else if (s.side) p.poly([[s.cx - 5, s.top], [s.cx + 3, s.top], [s.cx + 2, s.top + 3], [s.cx - 6, s.top + 4]], tube(CLOAK, s.cx - 6, 10))
      shoulders(k, (x, y, out) => {
        if (she) { if (out) leaf(p, [x - out * 3, y - 3], [x + out * 4, y + 3], 2.6, LEAF); else leaf(p, [x, y - 4], [x - 1, y + 4], 2.8, LEAF); return }
        if (out) { leaf(p, [x - out * 2, y - 1], [x + out * 4, y + 6], 3, FERN); leaf(p, [x - out * 4, y - 3], [x + out * 6, y + 1], 3.4, LEAF, LEAF[4]) } else { leaf(p, [x - 2, y - 3], [x - 3, y + 6], 3, FERN); leaf(p, [x + 1, y - 4], [x + 1, y + 6], 3.4, LEAF, LEAF[4]) }
      })
      if (!s.back && !she) gem(k, s.side ? s.cx + 3 : s.cx - 1 + s.turn, s.top, '#e8b23a')
    },
    head(k) {
      const { p, s, t, c } = k, { hx, hy, side, back, half, turn } = s, she = c.sex === 'f'
      if (back && !she) { plain.head(k); shawl(k, 6, 0) } else plain.head(k)
      if (!she && side) p.poly([[hx - 1, hy + 8], [hx + 5, hy + 9], [hx + 3, hy + 20], [hx - 1, hy + 21]], tube(t.hair, hx - 2, 7))
      // A short beard, close to the jaw.
      if (!she && !back) { p.part = PART.face; const d = (x: number, y: number) => t.hair[(x + y) % 3 ? 2 : 1]; if (side) { p.poly([[hx + 9, hy + 11], [hx + 11, hy + 14], [hx + 15, hy + 14], [hx + 15, hy + 17], [hx + 9, hy + 16]], d); p.rect(hx + 13, hy + 12, 3, 1, t.hair[1]) } else { p.rect(hx + turn * 0.5, hy + 11, 1, 3, d); p.rect(hx + 1 + turn * 0.5, hy + 12, 1, 3, d); p.rect(hx + 14, hy + 12, 1, 3, d); p.rect(hx + 15, hy + 11, 1, 2, d); p.rect(hx + 2 + turn * 0.5, hy + 14, 12 - turn * 0.5, 1, d); p.rect(hx + 3 + turn, hy + 15, 10 - turn, 1, d); p.rect(hx + 6 + turn, hy + 16, 4, 1, t.hair[1]) } p.part = PART.rest }
      // An elf's ears.
      const ear = (x: number, d: number) => { p.poly([[x, hy + 7], [x + d * 7, hy + 4], [x + d * 4, hy + 9], [x, hy + 11]], t.skin[d < 0 ? 2 : 1]); p.line(x + d, hy + 8, x + d * 4, hy + 6, t.skin[0]); if (she) p.rect(x + d * 2 - (d < 0 ? 1 : 0), hy + 10, 1, 2, GOLD[3]) }
      if (side) ear(hx + 6, -1); else { ear(hx, -1); if (!(half && !back)) ear(hx + 16, 1) }
      // Antlers: his broad, with three points to a side, and hers thin and close, with flowers at the root.
      const wood = she ? ramp(hex('#d9b88a')) : ANTLER
      const horn = (x: number, d: number, r: Ramp) => {
        if (she) { spike(k, [[x, hy + 1], [x + d * 4, hy - 4], [x + d * 4.6, hy - 9], [x + d * 2.4, hy - 14]], 2.4, r); spike(k, [[x + d * 4, hy - 4], [x + d * 8, hy - 8]], 1.8, r); spike(k, [[x + d * 4.6, hy - 9], [x + d * 7.4, hy - 13]], 1.6, r); return }
        spike(k, [[x, hy + 1], [x + d * 6, hy - 2], [x + d * 10, hy - 7], [x + d * 9, hy - 14]], 3, r); for (const [u, v, a, b] of [[4.6, -1.4, 3.6, -7.4], [10, -6.4, 14, -9.6], [9.6, -9, 5.8, -12.4]]) spike(k, [[x + d * u, hy + v], [x + d * a, hy + b]], 1.8, r)
      }
      if (side) { spike(k, [[hx + 12, hy + 1], [hx + 14, hy - 5], [hx + 12, hy - 12]], she ? 2 : 2.4, dim(wood)); spike(k, [[hx + 9, hy + 1], [hx + 4, hy - 2], [hx + 1, hy - 7], [hx + 3, hy - 14]], she ? 2.4 : 3, wood); spike(k, [[hx + 5, hy - 1], [hx + 7.4, hy - 7]], 1.8, wood); spike(k, [[hx + 1, hy - 7], [hx - 4, hy - 10]], 1.8, wood); if (!she) spike(k, [[hx + 1.6, hy - 9], [hx + 7, hy - 12]], 1.6, wood) }
      else { horn(hx + 3, -1, wood); horn(hx + 13, 1, wood) }
      const g = bright(GOLD); p.rect(hx, hy + 3, side ? 15 : 16, 1, tube(g, hx, 16)); if (!she) p.rect(hx, hy + 2, side ? 15 : 16, 1, tube(GOLD, hx, 16))
      if (!back) { const x = side ? hx + 13 : hx + 7 + turn; if (she) { gem(k, x, hy + 3, '#e8542a'); p.set(x, hy + 5, g[4]) } else { leaf(p, [x + 1, hy + 4], [x + 1, hy - 2], 1.8, LEAF); gem(k, x, hy + 2, '#8ff08a') } }
      if (she) for (const [x, y] of side ? [[5, 1], [8, 0], [2, 3]] : [[2, 0], [0, 3], [13, 0], [15, 3]]) blossom(p, hx + x, hy + y)
    },
  },
})

const BOG = ramp(hex('#34503c')), RAG = ramp(hex('#6a7a3c')), PLUM = ramp(hex('#4c2c58')), SATIN = ramp(hex('#7c2f78')), THORN = ramp(hex('#6e4a3a')), MOSS = ramp(hex('#4f8a34')), BONE = ramp(hex('#e6dec0')), VENOM = hex('#a8f03c'), SAP = hex('#5fae1e'), PALE = hex('#f2ffc4'), ROSE = hex('#e0489a')
const POISON: Ramp = [hex('#2c5a1c'), hex('#4c8a1e'), hex('#7cc82c'), hex('#b4f04c'), PALE]

const VIAL = ramp(hex('#7cc82c')), BROW = hex('#123a2a')
/** Smoke that goes straight up from what is lit, if there is room for it above. */
const smoke = (p: Pen, x: number, y: number, step: number) => { const t = step % 2 ? 1 : 0; for (const [u, v, r] of [[1, 6 + t, 1.9], [-1.5, 9.4 + t, 1.6], [0.6, 12.4 + t, 1.1]]) if (y - v > 3) p.ellipse(x + (t ? -u : u), y - v, r, r, globe(POISON, x + (t ? -u : u), y - v, r, r)) }
const thorns = (p: Pen, at: Along, all: readonly Pt[]) => { for (const [u, v] of all) shape(p, at, [[u - 1.4, v * 0.35], [u + 0.6, v], [u + 1.4, v * 0.35]], THORN[3]) }

/** A crooked staff with something lit in the crook of it: his is all knots and claws, and hers has a rose growing up it. */
const crook: Held = {
  carry: 'pole', long: 27,
  paint(p, at, { tail, step, c }) {
    const she = c.sex === 'f', pts: Pt[] = she ? [[-tail, 0], [-8, 0.8], [0, 0], [8, -1], [15, 0.6], [20, 4.4], [25, 4], [27, 0], [24.6, -3.4], [21, -2.6]] : [[-tail, 0], [-9, 1.4], [0, 0], [7, -1.6], [13, 0.8], [17, 4.4], [23, 5.4], [27, 2]]
    pts.slice(1).forEach((b, i) => limb(p, at(...pts[i]), at(...b), i < 4 ? 2.6 : 2.2, i < 4 ? 2.6 : 1.8, THORN, false))
    const [x, y] = at(21, 0.6), orb = (r: number) => p.ellipse(x, y, r, r, (u, v) => { const d = Math.hypot(u + 0.5 - x + 0.6, v + 0.5 - y + 0.6); return d < 1.2 ? PALE : d < r * 0.75 ? VENOM : step % 2 ? SAP : POISON[2] })
    if (!she) { for (const l of [[[14, 0], [18, -4.4], [23, -5], [26, -2.4]], [[-6, 1], [-4, 4]]] as Pt[][]) l.slice(1).forEach((b, i) => limb(p, at(...l[i]), at(...b), 2, 1.4, THORN, false)); thorns(p, at, [[4, 3.4], [10, -4], [20, 8]]); orb(3.4); smoke(p, x, y, step); return }
    orb(2.8); smoke(p, x, y - 2, step); thorns(p, at, [[5, 3], [20, 7.4], [26, 6]])
    for (const [u, v] of [[-10, 2], [-5, -2], [11, 2.4]]) { const [a, b] = at(u, v); p.rect(a - 1, b - 1, 2, 2, MOSS[3]) }
    const [a, b] = at(14, -1.6); p.ellipse(a, b, 2.4, 2.2, hex('#a8266e')); p.ellipse(a - 0.4, b - 0.5, 1.4, 1.2, ROSE); p.set(a - 1, b - 1, hex('#ffb0d8'))
  },
}
/** A small skull on a cord, with something still in it. */
const charm: Held = {
  carry: 'low', long: 13,
  paint(p, at, { step }) {
    // Beside a face it swings out of the way of it.
    const [x0, y0] = at(0), away = y0 < 32 && Math.abs(x0 - CX) < 13 ? (x0 < CX ? -4 : 4) : 0, x = Math.round(x0) + away + (step === 1 ? -1 : step === 3 ? 1 : 0), y = Math.round(y0) + 4
    p.line(x0, y0, x, y, HIDE[3]); p.stamp(x - 4, y, ['..wwwv..', '.wwwwwv.', 'wwwwwwwv', 'wkkwwkkv', 'wkgwwgkv', '.wwkkwv.', '.wvwvwv.'], { w: BONE[3], v: BONE[1], k: INK, g: VENOM })
    p.set(x - 3, y + 4, step % 2 ? VENOM : SAP)
  },
}
/** A round flask of something that has to be kept moving. */
const flask: Held = {
  carry: 'low', long: 14,
  paint(p, at, { step }) {
    const [x0, y0] = at(0), x = Math.round(x0) + (step === 1 ? -1 : step === 3 ? 1 : 0), y = Math.round(y0) + 3, glass = hex('#d8f0e4')
    p.rect(x - 1, y, 2, 2, HIDE[3]); p.rect(x - 2, y + 2, 4, 1, glass); p.rect(x - 1, y + 3, 2, 2, POISON[3])
    p.ellipse(x, y + 7.5, 4, 3.6, (u, v) => (v < y + 6 ? glass : v === y + 6 ? PALE : u < x - 1 ? VENOM : u > x + 1 ? POISON[1] : POISON[2])); p.rect(x - 3, y + 6, 1, 2, PALE); p.set(x + (step % 2 ? 1 : 0), y + 8, PALE); p.set(x + (step % 2 ? 0 : 1), y + 9, VENOM)
  },
}

const warlock = (c: Build): Build => ({
  ...c, hold: crook, also: charm,
  art: {
    behind(k) {
      const { s, p, t } = k
      if (s.back) return
      caped(k, PLUM, { long: 0.92, wide: 4.5, ragged: true, lining: PLUM })
      // Hair in thin wet strings.
      for (const x of s.side ? [0, 3] : [0, 3, 13, 16]) { const o = x < 8 ? -1 : 1, X = s.hx + x; limb(p, [X, s.hy + 6], [X + o, s.hy + 16], 2.4, 2, t.hair, false); limb(p, [X + o, s.hy + 16], [X + o * 0.4 - s.swing * 0.5, s.hy + 24], 2, 1, t.hair, false) }
    },
    leg(k, l) { legged(k, l, k.t.legs, k.t.boots, { up: 0.6, cuff: null }) },
    skirt(k) {
      const { s, p } = k, m = s.cx + s.turn, end = s.foot - 1 - (s.aloft || s.sat ? 5 : 0)
      skirted(k, BOG, { long: 0.88, flare: 2.4, hem: ramp(SAP), deep: 1, from: s.hip - 3 })
      // Tatters, each of another cloth.
      if (!s.back) for (const [x, r, l] of (s.side ? [[-2, PLUM, 1], [3, RAG, 3]] : [[-6, RAG, 3], [6, PLUM, 2], [0, RAG, 0]]) as [number, Ramp, number][]) p.poly([[m + x - 2, s.hip], [m + x + 2, s.hip], [m + x * 1.2 + 2, end - l - 3], [m + x * 1.2 + 0.6, end - l], [m + x * 1.2 - 0.6, end - l - 3], [m + x * 1.2 - 2, end - l - 1]], tube(r, m + x - 2, 4))
    },
    trunk(k) {
      const { p, s } = k, { cx, top, hip, side, back, turn } = s, m = cx + turn
      band(k, top, hip, clothed(k, BOG))
      if (!back) {
        // Somebody's ribs, worn outside.
        if (side) for (let i = 0; i < 3; i++) p.rect(cx + 1, top + 4 + i * 2, 4 - i * 0.5, 1, BONE[2])
        else { for (let i = 0; i < 3; i++) for (const d of [-1, 1]) { const y = top + 4 + i * 2, w = 5 - i; p.rect(d < 0 ? m - w : m, y, w, 1, BONE[d < 0 ? 3 : 1]); p.set(d < 0 ? m - w : m + w - 1, y + 1, BONE[1]) } p.rect(m - 1, top + 3, 2, 7, BONE[2]) }
      }
      belt(k, THORN, null)
      if (!back) for (const x of side ? [3] : [-6, 4]) { const X = (side ? cx : m) + x; p.rect(X, hip - 1, 3, 1, THORN[3]); p.rect(X, hip, 3, 4, u => (u === X ? PALE : u === X + 1 ? VENOM : SAP)) }
    },
    arm(k, a) { sleeved(k, a, BOG, { bare: 0.55, w: 5, cuff: null }) },
    mantle(k) {
      const { s, p } = k
      if (s.back) caped(k, PLUM, { long: 0.92, wide: 3, ragged: true })
      shoulders(k, (x, y, out) => {
        // Moss grown thick on both shoulders, and from the one a skull with horns looks out.
        const X = x + out, r = s.side ? 5.4 : 5
        p.ellipse(X, y, r + 0.8, 4.6, (u, v) => (p.over(u, v) ? MOSS[0] : null)); p.ellipse(X, y, r, 3.8, globe(MOSS, X, y, r, 3.8)); for (let u = -4; u <= 4; u += 2) p.rect(X + u, y + 2, 1, 3 + ((u + 8) % 3), MOSS[u < 0 ? 2 : 1])
        if (s.side || out === (s.back ? -1 : 1)) {
          const L = X - 4 + out, T = y - 5
          for (const d of [-1, 1]) spike(k, [[X + d * 3, T + 1], [X + d * 6, T - 1], [X + d * 6.5, T - 5]], 2, BONE)
          if (s.back) p.ellipse(X, T + 3.5, 4, 3.8, globe(BONE, X, T + 3.5, 4, 3.8)); else p.stamp(L, T, ['.wwwwwv.', 'wwwwwwwv', 'wkkwwkkv', 'wkkwwkkv', '.wwwwwv.', '..wkkv..', '..wwvv..', '...wv...'], { w: BONE[3], v: BONE[1], k: INK })
        } else for (const [u, v] of [[-3, -5], [1, -7], [4, -3]]) spike(k, [[X + (u * out || u) * 0.6, y - 1], [X + (u * out || u) * 1.6, y + v]], 2.2, THORN)
      })
    },
    head(k) {
      const { p, s, t } = k, { hx, hy, side, back, turn } = s, skin = t.skin
      plain.head(k)
      if (back) for (const x of [1, 4, 7, 10, 13]) limb(p, [hx + x + 1, hy + 9], [hx + x + (x < 7 ? 0 : 1), hy + 19 + (x % 3) * 2], 2.6, 1.2, t.hair, false)
      else {
        p.part = PART.face
        // Sunken about the eyes, hollow in the cheek, a hooked nose, and a sneer that is higher at one end.
        const hollow = mix(skin[0], hex('#3a2a4a'), 0.35), lip = hex('#4a1a2e')
        if (side) { p.rect(hx + 10, hy + 6, 5, 1, hollow); p.rect(hx + 10, hy + 7, 1, 4, hollow); for (let i = 0; i < 5; i++) p.rect(hx + 10 + i, hy + 3 + (i >> 1) + (i > 3 ? 1 : 0), 1, 2, INK); p.rect(hx + 11, hy + 11, 3, 1, hollow); p.poly([[hx + 9, hy + 12], [hx + 12, hy + 13], [hx + 11, hy + 16], [hx + 9, hy + 15]], skin[0]); p.rect(hx + 16, hy + 10, 2, 2, skin[2]); p.set(hx + 17, hy + 12, skin[1]); p.rect(hx + 12, hy + 13, 4, 1, lip); p.set(hx + 11, hy + 12, lip); p.set(hx + 14, hy + 14, BONE[4]) }
        else {
          const x = hx + turn
          for (const [a, w] of [[2, 5], [9, turn ? 4 : 5]]) { p.rect(x + a, hy + 6, w, 1, hollow); p.rect(x + a + (a > 5 ? 0 : 1), hy + 11, w - 1, 1, hollow) }
          p.poly([[x + 1, hy + 11], [x + 4, hy + 13], [x + 4, hy + 15], [x + 2, hy + 14]], skin[0]); p.poly([[x + 15 - turn, hy + 11], [x + 12, hy + 13], [x + 12, hy + 15], [x + 14 - turn, hy + 14]], skin[0])
          for (const [a, d] of [[2, 1], [13, -1]] as const) for (let i = 0; i < 5; i++) p.rect(x + a + d * i, hy + 3 + (i >> 1) + (i > 3 ? 1 : 0), 1, 2, i < 1 ? hollow : INK)
          p.rect(x + 7, hy + 9, 1, 3, skin[4]); p.rect(x + 8, hy + 9, 1, 3, skin[0]); p.set(x + 7, hy + 12, skin[0])
          p.rect(x + 5, hy + 12, 7, 3, (u, v) => (v === hy + 12 && u < x + 9 ? null : skin[2])); p.set(x + 5, hy + 14, lip); p.rect(x + 6, hy + 14, 3, 1, lip); p.rect(x + 8, hy + 13, 3, 1, lip); p.set(x + 11, hy + 12, lip); p.set(x + 9, hy + 14, BONE[4]); p.set(x + 7, hy + 15, skin[1])
        }
        p.part = PART.rest
        // A wisp of moss on the chin.
        const x = side ? hx + 12 : hx + 8 + turn; limb(p, [x, hy + 16], [x + 0.6, hy + 21], 3, 1, t.hair, false)
      }
      // A crown of thorns as long as fingers, no two alike.
      p.rect(hx - 1, hy + 1, side ? 16 : 18, 2, (x, y) => THORN[(x + y * 2) % 3 + 1]); p.rect(hx - 1, hy + 3, side ? 16 : 18, 1, (x, y) => (p.over(x, y) ? (x % 4 === 1 ? THORN[2] : THORN[0]) : null))
      for (const [u, v, w] of side ? [[1, -5, -4], [5, -10, -3], [9, -8, 0], [13, -11, 2]] : [[0, -4, -5], [3, -12, -3], [7, -7, 1], [11, -13, 2], [16, -6, 4]]) { spike(k, [[hx + u, hy + 2], [hx + u + w * 0.2, hy + v * 0.5], [hx + u + w, hy + v]], 3, THORN); spike(k, [[hx + u + w * 0.3, hy + v * 0.5], [hx + u + w * 0.3 + (w < 0 ? 3 : -3), hy + v * 0.5 - 3]], 1.6, THORN) }
      for (const u of side ? [3, 11] : [2, 8, 13]) { p.rect(hx + u, hy + 1, 2, 2, VENOM); p.set(hx + u, hy + 1, PALE) }
    },
  },
})

/** Her hair goes its own way: long locks that curl outward at their ends, with thorns caught in them. */
function wild(k: Kit) {
  const { s } = k, { hx, hy, side, back, half, swing } = s, h = k.t.hair, blow = s.aloft ? 3 : 0
  const lock = (x: number, y: number, d: number, l: number) => spike(k, [[x, y], [x + d * 4, y + l * 0.35], [x + d * 3, y + l * 0.7], [x + d * (6 + blow) - swing, y + l]], 4.6, h)
  for (const [x, y, d, l] of side ? [[3, 6, -1, 13], [1, 11, -1, 15], [3, 17, -1, 15]] : back ? [[3, 8, -1, 12], [2, 13, -1, 14], [4, 20, -1, 12], [13, 8, 1, 12], [14, 13, 1, 14], [12, 20, 1, 12], [8, 20, 0.2, 14]] : [[3, 5, -1, 12], [2, 11, -1, 15], [13, 5, 1, 12], [14, 11, 1, 15]]) if (!(half && d === 1)) lock(hx + x, hy + y, d, l)
  for (const [x, y, d] of side ? [[-3, 13, -1], [-4, 21, -1]] : back ? [[3, 12, -1], [6, 21, -1], [12, 16, 1]] : [[-3, 12, -1], [-4, 21, -1], [19, 12, 1], [20, 21, 1]]) if (!(half && d > 0)) spike(k, [[hx + x - d * 2, hy + y], [hx + x + d * 3, hy + y - 2]], 2, THORN)
}

const witch = (c: Build): Build => ({
  ...c, hold: crook, also: flask,
  art: {
    behind(k) {
      const { s, p } = k
      if (s.back) return
      hang(k, 13, 3, 1.4); wild(k)
      // The train of her gown.
      if (!s.aloft && !s.sat) { const a = s.side ? s.cx - 11 : s.cx - 9, b = s.side ? s.cx : s.cx + 9; p.poly([[s.cx - 4, s.hip], [s.cx + (s.side ? 0 : 4), s.hip], [b, s.foot - 1], [a, s.foot - 1]], tube(PLUM, a, b - a)) }
    },
    leg(k, l) { legged(k, l, k.t.skin, k.t.boots, { up: 0.86, cuff: VIAL }) },
    skirt(k) {
      const { s, p } = k
      skirted(k, SATIN, { long: 0.94, flare: 2.6, hem: VIAL, deep: 1, from: s.hip - 4 })
      // Slit to the thigh, with one high boot before it.
      const l = s.legs.find(l => (s.side || s.half ? l.near : l.who === 'l'))
      if (!s.back && l && !s.sat && l.toe !== 'hidden') { const x = l.hip[0] + (s.half ? 0 : s.side ? 1.5 : 0.5), n = Math.round(l.hip[1]); p.poly([[x - 0.5, n + 1], [x + 1, n + 1], [l.knee[0] + 3.4, l.knee[1] + 1], [l.ankle[0] + 3.4, l.ankle[1] + 1], [l.ankle[0] - 3.4, l.ankle[1] + 1], [l.knee[0] - 3.4, l.knee[1] + 1]], PLUM[0]); limb(p, [x, n + 4], l.knee, 2.6, 4.2, k.t.skin, false); legged(k, { ...l, hip: [x, n + 4.4] }, k.t.skin, k.t.boots, { up: 0.86, cuff: VIAL, w: 4.6 }) }
      // A bramble climbs up it.
      if (s.view === 'front' && !s.sat) { const x = s.cx - 5; for (const [u, v] of [[0, 9], [-1, 7], [0, 5], [1, 3]]) { p.set(x + u, s.hip + v - 2, MOSS[2]); p.set(x + u, s.hip + v - 1, MOSS[1]) } p.rect(x - 2, s.hip + 4, 2, 2, ROSE) }
    },
    trunk(k) {
      const { p, s, t } = k, { cx, top, hip, side, back, turn } = s, m = cx + turn
      band(k, top, hip, clothed(k, SATIN))
      // A corset the color of a bruise, laced in green.
      band(k, top + 7, hip - 1, (x, y) => { const [a, b] = k.span(y), u = (x + 0.5 - a) / (b - a); return PLUM[u < 0.2 ? 3 : u < 0.72 ? 2 : 1] })
      if (back) return
      if (side) { p.rect(cx + 1, top, 4, 3, t.skin[2]); for (let y = top + 7; y < hip - 1; y += 2) p.set(cx + 4, y, VENOM); return }
      p.poly([[m - 6, top], [m + 6, top], [m + 5, top + 3], [m + 2, top + 4], [m, top + 6], [m - 2, top + 4], [m - 5, top + 3]], (x, y) => t.skin[y === top ? 1 : x > m + 3 ? 1 : 2])
      for (let y = top + 7; y < hip - 1; y++) p.set(m - 1 + ((y - top) % 2), y, (y - top) % 2 ? VENOM : SAP)
      p.rect(m - 3, top + 1, 6, 1, INK); gem(k, m - 1, top + 1, '#a8f03c')
    },
    arm(k, a) { sleeved(k, a, k.t.skin, { fore: PLUM, hand: PLUM, cuff: null, w: 3.6 }) },
    mantle(k) {
      const { p } = k
      // Leaves with thorns to them, off the shoulder.
      shoulders(k, (x, y, out) => { if (out) { leaf(p, [x - out * 3, y - 2], [x + out * 3, y + 6], 3, LEAF); spike(k, [[x + out * 2, y], [x + out * 5, y - 5]], 2, THORN) } else { leaf(p, [x + 1, y - 2], [x - 2, y + 6], 2.8, LEAF); spike(k, [[x - 1, y], [x - 5, y - 4]], 2, THORN) } })
    },
    head(k) {
      const { p, s } = k, { hx, hy, side, back, half, turn } = s
      plain.head(k)
      if (back) { shawl(k, 11, 2, 1.4); wild(k) }
      else {
        const h = k.t.hair
        if (side) p.poly([[hx - 1, hy + 5], [hx + 6, hy + 8], [hx + 5, hy + 20], [hx, hy + 25], [hx - 3, hy + 18]], fall(h, hx - 3, 10, 1))
        // One long wave of it falls over half her forehead.
        else { curtains(k, 14, 3, 1); p.poly([[hx + 5 + turn, hy + 2], [hx + 16, hy + 2], [hx + 17, hy + 10], [hx + 14 + turn * 0.5, hy + 9], [hx + 13 + turn * 0.5, hy + 6], [hx + 10 + turn * 0.5, hy + 4]], fall(h, hx + 6, 12, 1)) }
        p.part = PART.face
        // A corner of the mouth that knows better, and a beauty spot.
        if (!side) { p.set(hx + 10 + turn, hy + 12, hex('#7a1a4a')); p.set(hx + 4 + turn, hy + 13, INK); for (const [a, d] of [[2, 1], [13 - (turn ? 1 : 0), -1]] as const) [1, 0, 0, 1].forEach((v, i) => p.set(hx + turn + a + d * i, hy + 4 + v, BROW)) } else p.set(hx + 11, hy + 13, INK)
        p.part = PART.rest
      }
      // Her crown is a bramble in flower.
      p.rect(hx - 1, hy + 1, side ? 16 : 18, 2, (x, y) => ((x + y) % 4 === 0 ? MOSS[3] : THORN[(x + y) % 3 + 1]))
      for (const [u, v, w] of side ? [[2, -5, -5], [6, -9, -3], [11, -8, 0], [14, -5, 2]] : [[0, -5, -5], [4, -9, -2], [8, -12, 0], [12, -9, 2], [16, -5, 5]]) spike(k, [[hx + u, hy + 2], [hx + u + w * 0.7, hy + v * 0.4], [hx + u + w, hy + v]], 2.2, THORN)
      const rose = (x: number, y: number) => { p.ellipse(x, y, 2.6, 2.4, hex('#a8266e')); p.ellipse(x - 0.4, y - 0.4, 1.6, 1.5, ROSE); p.set(x - 1, y - 1, hex('#ffb0d8')) }
      if (side) { rose(hx + 8, hy + 1); rose(hx + 3, hy + 3) } else { rose(hx + 2, hy + 2); if (!half) rose(hx + 14, hy + 2) }
      if (!back) gem(k, side ? hx + 13 : hx + 7 + turn, hy + 1, '#a8f03c')
    },
  },
})

export const GREEN: [Calling, Calling] = [
  {
    name: 'Warden', line: 'Speaks for the trees. The trees would like you to step back.',
    man: warden(dress('#d9a06c', '#7a4220', '#45a848', '#d8a83a', '#a58a58', 'folk', { locks: 'swept', boots: hex('#6e4628'), face: { eyes: hex('#3f9a4c'), brow: 'level', mouth: 'smile', jaw: 'square' } })),
    woman: warden(dress('#94603c', '#c2602a', '#45a848', '#d8a83a', '#a58a58', 'folk', { sex: 'f', locks: 'waves', boots: hex('#6e4628'), lips: hex('#a84a3c'), face: { eyes: hex('#6fd05a'), brow: 'arch', mouth: 'smile', brows: hex('#5a2818') } })),
  },
  {
    name: 'Hexer', line: 'Has a cure for everything, once you have caught it.',
    man: warlock(dress('#cdcba6', '#3a4636', '#34503c', '#4c2c58', '#2f3428', 'folk', { locks: 'swept', boots: hex('#3a2f2a'), face: { eyes: hex('#a8f03c'), brow: 'fierce', mouth: 'calm', jaw: 'gaunt', lids: 'glow' } })),
    woman: witch(dress('#ecd6c0', '#1f6a48', '#7c2f78', '#4c2c58', '#2f3428', 'folk', { sex: 'f', locks: 'swept', boots: hex('#7a4632'), lips: hex('#c0246e'), face: { eyes: hex('#6cc020'), brow: 'arch', mouth: 'lips', lids: 'sultry', shade: hex('#8a3a8a'), brows: hex('#123a2a') } })),
  },
]
