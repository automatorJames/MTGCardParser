import { hex, mix, type RGB } from '../pixels.ts'
import { type Build, dress } from '../people/build.ts'
import { type Along, type Held, HIDE, knob, rod, shape, STEEL } from '../people/held.ts'
import { band, belt, caped, type Kit, legged, plain, scaled, skirted, sleeved } from '../people/parts.ts'
import { bright, dim, globe, limb, metal, PART, type Pen, type Pt, type Ramp, ramp, tube } from '../people/pen.ts'
import { type Calling, gem, INK, kneecap, pauldrons, shoulders, spike } from './kit.ts'

// Red: the Dragonguard, who got the scales as a present, and the Reaver, who takes his presents himself.

const AMBER = metal(hex('#c98434')), BRONZE = metal(hex('#b06a2c')), GREAVE = metal(hex('#7c4628')), LACQUER = metal(hex('#a82a24')), SCARLET = ramp(hex('#c22a20')), GOLD = metal(hex('#e6ae3c')), WING = ramp(hex('#b3261c')), OX = ramp(hex('#5e2420')), DUSK = ramp(hex('#4a2a34')), IVORY = ramp(hex('#e6d8b4'))
const FLAME = hex('#ff8a1a'), SPARK = hex('#ffe04a')

/** Paints over bare skin only, and leaves eyes, brows and lips as they are: f gets the tone that is there, from 0 to 4. */
function stain(k: Kit, x0: number, y0: number, w: number, h: number, f: (x: number, y: number, tone: number) => RGB | null) {
  const { p, t: { skin } } = k
  p.part = PART.face
  for (let y = y0; y < y0 + h; y++) for (let x = x0; x < x0 + w; x++) {
    const i = ((y + p.dy) * p.w + (p.axis === null ? x : p.axis * 2 - 1 - x) + p.dx) * 4, tone = p.data[i + 3] ? skin.findIndex(c => c.every((n, j) => Math.abs(n - p.data[i + j]) <= 1)) : -1
    if (tone >= 0) { const c = f(x, y, tone); if (c) p.set(x, y, c) }
  }
  p.part = PART.rest
}

/** Small scales, each with a light on it and its edge in the shade, that go round the body. */
const scales = (k: Kit, r: Ramp) => (x: number, y: number): RGB => {
  const v = y - k.s.top + 60, row = v >> 1, u = (((x - k.s.cx + (row & 1 ? 2 : 0)) % 4) + 4) % 4, [a, b] = k.span(y), t = (x + 0.5 - a) / (b - a)
  const n = (v & 1 ? [1, 1, 2, 1] : [1, 2, 3, 2])[u] + (t < 0.3 ? 1 : t > 0.76 ? -1 : 0)
  return r[Math.max(0, Math.min(4, n))]
}

/** The same line, on which whatever goes aside is as narrow as it has to be for a blade so wide to stay in the picture, as if it were turned a little. */
function turned(p: Pen, at: Along, on: number, wide: number, f: number): Along {
  const x = at(on)[0], out = at(on, wide * f)[0] - x, room = out < 0 ? x - 1.6 : p.w - 1.6 - x, k = Math.abs(out) > room ? Math.max(0.3, room / Math.abs(out)) : 1
  return (u, v = 0) => at(u, v * f > 0 ? v * k : v)
}

/** A broad blade, a short hook and a point at the end of a pole, with a red tassel under them. */
const halberd: Held = {
  carry: 'pole', long: 27,
  paint(p, line, { tail, flip: f }) {
    const at = turned(p, line, 14, 8.8, f)
    rod(p, at, -tail, 16, 2, OX); knob(p, at, -tail, 1.4, GOLD); rod(p, at, -4, 4, 2.6, HIDE)
    shape(p, at, [[11, 1 * f], [8, 6 * f], [10, 8 * f], [14, 8.8 * f], [18, 8 * f], [21, 5.4 * f], [18, 1 * f]], STEEL[2])
    shape(p, at, [[8, 6 * f], [10, 8 * f], [14, 8.8 * f], [18, 8 * f], [21, 5.4 * f], [17, 6.2 * f], [13, 6.8 * f]], STEEL[4])
    shape(p, at, [[11, 1 * f], [10.4, 3 * f], [13, 4 * f], [16, 3.6 * f], [18, 1 * f]], STEEL[1])
    shape(p, at, [[17, 0], [14, -4.2 * f], [13, -1 * f]], STEEL[3])
    shape(p, at, [[18, -1.8], [22, -1.8], [27, 0], [22, 1.8], [18, 1.8]], STEEL[4]); shape(p, at, [[18, 0], [27, 0], [22, 1.8 * f], [18, 1.8 * f]], STEEL[2])
    rod(p, at, 10, 18, 2.4, GOLD); limb(p, at(9.4, -0.5 * f), at(5.6, -1.4 * f), 3, 1.8, SCARLET, false)
  },
}

/** A dragon's wing on a helm or a diadem: gold along its upper edge, from the root over the wrist to the first tip, and scarlet skin below that, scalloped between the tips. */
function wing(k: Kit, root: Pt, wrist: Pt, tips: readonly Pt[], dark: boolean) {
  const p = k.p, skin = dark ? [WING[0], WING[1], WING[1]] : [WING[1], WING[2], WING[3]], g = dark ? GOLD : bright(GOLD), edge: [number, number][] = [[...root], [...wrist]]
  tips.forEach((t, i) => { edge.push([...t]); const n = tips[i + 1]; if (n) edge.push([((t[0] + n[0]) / 2) * 0.72 + wrist[0] * 0.28, ((t[1] + n[1]) / 2) * 0.72 + wrist[1] * 0.28]) })
  const far = Math.hypot(tips[0][0] - wrist[0], tips[0][1] - wrist[1])
  p.poly(edge, (x, y) => { const d = Math.hypot(x + 0.5 - wrist[0], y + 0.5 - wrist[1]) / far; return skin[d < 0.45 ? 0 : d < 0.85 ? 1 : 2] })
  tips.slice(1).forEach(t => limb(p, wrist, t, 1, 0.8, dim(WING), false)); limb(p, wrist, tips[0], 2, 1, g, false); limb(p, root, wrist, 2.2, 2, g, false)
}

const dragonguard = (c: Build): Build => {
  const she = c.sex === 'f', cape = { long: she ? 0.88 : 0.74, wide: she ? 4 : 5, hem: GOLD }
  return {
    ...c, hold: halberd,
    art: {
      behind(k) { if (!k.s.back) caped(k, SCARLET, cape); plain.behind({ ...k, t: { ...k.t, cape: null } }) },
      leg(k, l) { legged(k, l, DUSK, she ? LACQUER : GREAVE, { up: she ? 0.9 : 0.72, cuff: GOLD }); kneecap(k, l, GOLD, she ? 2 : 2.4) },
      skirt(k) {
        const { p, s } = k
        skirted(k, SCARLET, { long: she ? 0.56 : 0.46, flare: she ? 2.6 : 2, hem: GOLD, deep: 1 })
        // Plates hang over it from the belt.
        const y = s.hip - 1, r = she ? AMBER : BRONZE
        for (const d of s.side ? [-3, 3] : she ? [-5.5, 5.5] : [-6, 6]) { const x = s.cx + d + (s.back ? 0 : s.turn * 0.5), w = 2.6; p.poly([[x - w, y], [x + w, y], [x + w, y + 4], [x, y + 7], [x - w, y + 4]], globe(r, x, y + 2, w + 1.4, 6)); p.line(x - w, y + 4, x, y + 6, GOLD[3]); p.line(x, y + 6, x + w - 1, y + 4, GOLD[1]) }
      },
      trunk(k) {
        const { p, s } = k, { cx, top, hip, side, back, turn } = s, m = cx + turn
        band(k, top, hip, scales(k, she ? AMBER : BRONZE))
        if (she) {
          // A gorget and a girdle of gold leave the scales between them.
          band(k, top, top + 2, tube(GOLD, cx - 7, 14))
          if (!back) { band(k, top + 7, hip - 2, (x, y) => (side ? null : Math.abs(x + 0.5 - m) < 1.6 - (y - top - 7) * 0.2 ? GOLD[x < m ? 3 : 2] : null)); if (!side) { p.line(m - 6, top + 6, m - 1, top + 8, GOLD[3]); p.line(m + 5, top + 6, m, top + 8, GOLD[1]) } }
        } else {
          band(k, top, top + 2, tube(GOLD, cx - 8, 16))
          // A dragon in gold on the red of the tabard, which falls down the front.
          if (!back) {
            const x0 = side ? cx + 1 : m - 4, w = side ? 5 : 8
            for (let y = top + 2; y < hip; y++) p.rect(x0, y, Math.min(w, k.span(y)[1] - x0), 1, x => SCARLET[x < x0 + 2 ? 3 : x < x0 + w - 2 ? 2 : 1])
            p.stamp(side ? cx : m - 4, top + 4, ['l......g', 'll.lg.gg', '.lllggg.', '..llgg..', '...lg...'].map(r => (side ? r.slice(2, 7) : r)), { l: GOLD[4], g: GOLD[3] })
          }
        }
        belt(k, OX, GOLD)
      },
      arm(k, a) { sleeved(k, a, she ? DUSK : SCARLET, { fore: she ? LACQUER : undefined, hand: OX, cuff: GOLD, w: she ? 4 : 5.2 }) },
      mantle(k) {
        const { s } = k
        if (she) pauldrons(k, LACQUER, GOLD, 4.2, 4)
        else { pauldrons(k, BRONZE, GOLD, 5.4, 4.6); shoulders(k, (x, y, out) => spike(k, [[x + out * 3.4, y - 3], [x + out * 5.4, y - 7]], 2.6, IVORY)) }
        if (s.back) caped(k, SCARLET, { ...cape, wide: she ? 3 : 4 })
        else if (!s.side) for (const d of [-1, 1]) gem(k, s.cx - 1 + s.turn * 0.6 + d * (she ? 5 : 6), s.top, '#ffb030')
      },
      head(k) {
        plain.head(k)
        const { p, s, t } = k, { hx, hy, side, back, half, turn } = s, cx = hx + 8, g = bright(GOLD)
        if (she) {
          // A diadem with two small wings, over her own hair.
          p.rect(side ? hx + 1 : hx, hy + 2, side ? 14 : half && back ? 14 : 16, 2, tube(GOLD, hx, 16))
          if (!back) { const x = side ? hx + 13 : cx - 1 + turn; p.poly([[x - 1, hy + 3], [x + 1, hy - 3], [x + 3, hy + 3]], g[2]); gem(k, x, hy + 1, '#ff5a28') }
          const w = (x: number, d: number, dark: boolean) => wing(k, [x, hy + 3], [x - d * 0.4, hy - 6], [[x + d * 7.4, hy - 12], [x + d * 5.4, hy - 6.4], [x + d * 2.6, hy - 1]], dark)
          if (side) wing(k, [hx + 7, hy + 3], [hx + 4, hy - 7], [[hx - 6, hy - 13], [hx - 6, hy - 6], [hx - 3, hy]], false); else { w(hx, -1, false); w(hx + 16 - (half ? 2 : 0), 1, !half) }
          if (!back && !side) p.set(hx + 1 + turn, hy + 12, GOLD[4])
          return
        }
        // A smile that shows through the beard.
        if (!back) { const x = side ? hx + 12 : cx - 3 + turn, lip = hex('#5a1a18'); p.rect(x + 1, hy + 13, side ? 3 : 4, 1, lip); p.set(x, hy + 12, lip); if (!side) p.set(x + 5, hy + 12, lip); p.rect(x + 2, hy + 13, 2, 1, hex('#fff4e4')); p.rect(x + 1, hy + 14, side ? 3 : 4, 1, t.hair[3]) }
        // A helm made like a dragon's head: its upper jaw is over the brow, and its wings stand up at the sides.
        const dome = globe(BRONZE, cx, hy + 2, 10, 8, true)
        const w = (x: number, d: number, dark: boolean) => wing(k, [x, hy + 5], [x - d * 1.4, hy - 8], [[x + d * 8, hy - 15], [x + d * 6.6, hy - 7.6], [x + d * 3, hy - 2]], dark)
        if (!side) { w(hx - 1, -1, false); w(hx + 17 - (half ? 2 : 0), 1, !half) }
        p.poly(side ? [[hx - 1, hy + 9], [hx - 1, hy], [cx - 5, hy - 5], [cx + 4, hy - 5], [hx + 15, hy - 1], [hx + 18, hy + 1], [hx + 18, hy + 4], [hx + 6, hy + 4], [hx + 5, hy + 10]] : back ? [[hx - 1, hy + 11], [hx - 1, hy], [cx - 5, hy - 5], [cx + 5, hy - 5], [hx + 17, hy], [hx + 17 - (half ? 2 : 0), hy + 11]] : [[hx - 1, hy + 8], [hx - 1, hy], [cx - 5, hy - 5], [cx + 5, hy - 5], [hx + 17, hy], [hx + 17, hy + 8], [hx + 15, hy + 4], [hx + 1 + turn, hy + 4]], dome)
        if (back) { for (const y of [5, 8]) p.rect(hx - 1, hy + y, half ? 16 : 18, 1, tube([BRONZE[0], BRONZE[0], BRONZE[1], BRONZE[1], BRONZE[1]], hx - 1, 18)); p.rect(hx - 1, hy + 10, half ? 16 : 18, 1, tube(GOLD, hx - 1, 18)); p.rect(cx - 1, hy - 5, 2, 15, (_, y) => GOLD[y % 3 ? 3 : 1]); return }
        if (side) {
          p.rect(hx + 6, hy + 4, 12, 1, tube(GOLD, hx + 4, 16)); for (const x of [9, 12, 15]) p.rect(hx + x, hy + 5, 1, 1, IVORY[4]); p.rect(hx + 11, hy, 3, 1, INK); p.rect(hx + 12, hy, 1, 1, SPARK); p.set(hx + 16, hy + 1, BRONZE[0]); p.line(hx + 9, hy - 2, hx + 14, hy - 1, GOLD[4])
          wing(k, [hx + 5, hy + 5], [hx + 4, hy - 9], [[hx - 8, hy - 15], [hx - 9, hy - 7], [hx - 5, hy]], false)
        } else {
          const m = cx + turn
          p.rect(hx + turn, hy + 4, 16 - turn, 1, tube(GOLD, hx, 16)); for (const x of [-6, -3, 2, 5]) p.rect(m + x, hy + 5, 1, x === -3 || x === 2 ? 1 : 2, IVORY[4])
          for (const d of [-1, 1]) { const x = d < 0 ? m - 6 : m + 3; p.line(d < 0 ? x : x + 2, hy - 1, d < 0 ? x + 2 : x, hy, GOLD[4]); p.rect(x, hy, 3, 1, INK); p.set(x + 1, hy, SPARK) }
          p.rect(m - 1, hy - 5, 2, 8, (x, _) => GOLD[x < m ? 4 : 2]); p.set(m - 2, hy + 2, BRONZE[0]); p.set(m + 1, hy + 2, BRONZE[0])
        }
      },
    },
  }
}

const SOOT = metal(hex('#5c6070')), STEELY = metal(hex('#9aa2b4')), PELT = ramp(hex('#7d7a80')), FROST = ramp(hex('#cfc6c0')), JET = ramp(hex('#3a2a30')), WINE = ramp(hex('#74182a')), RAG = ramp(hex('#a01c1c')), GORE = hex('#c01a16')

/** An axe with a beard, notches in its edge and a spike behind. The woman's is a crescent with a golden throat. */
const axe = (she: boolean): Held => ({
  carry: 'bow', long: 22,
  paint(p, line, { flip: f }) {
    const iron = she ? STEELY : SOOT, at = turned(p, line, 19, 9.4, f)
    rod(p, at, -9, 20, 2.2, she ? JET : ramp(hex('#5c4030'))); rod(p, at, -3, 4, 2.8, she ? WINE : HIDE); knob(p, at, -9, 1.6, she ? GOLD : SOOT)
    const edge: Pt[] = she ? [[6, 4.6 * f], [9, 7.4 * f], [14, 9 * f], [19, 7.6 * f], [23, 4 * f]] : [[5, 6 * f], [8, 8 * f], [13, 9 * f], [18, 8.8 * f], [22, 7 * f]]
    const inner: Pt[] = she ? [[20, 5 * f], [14, 6.4 * f], [9, 5 * f]] : [[18, 6.4 * f], [13, 6.6 * f], [8, 5.8 * f]]
    shape(p, at, [[11, 0], [9, 3 * f], ...edge, [18, 3 * f], [17, 0]], iron[2]); shape(p, at, [[11, 0], [10, 3 * f], [14, 4.4 * f], [17.6, 3 * f], [17, 0]], iron[1]); shape(p, at, [...edge, ...inner], STEEL[4])
    shape(p, at, [[17, -0.5 * f], [13.4, -3.6 * f], [12, -0.5 * f]], iron[3])
    if (!she) { shape(p, at, [[10, 9.4 * f], [11, 7 * f], [12, 9.4 * f]], iron[1]); shape(p, at, [[15, 9.4 * f], [16.2, 7.4 * f], [17.4, 9.4 * f]], GORE); shape(p, at, [[18, 7 * f], [19, 9 * f], [21.6, 7.4 * f]], GORE) }
    rod(p, at, 11, 17.4, 2.8, she ? GOLD : bright(SOOT)); shape(p, at, [[18, -1.4], [23, 0], [18, 1.4]], iron[4])
  },
})

/** Fur, in tufts: across the shoulders from x0 to x1, so deep, with a ragged edge. */
function fur(k: Kit, r: Ramp, x0: number, x1: number, y0: number, deep: (t: number) => number) {
  for (let x = Math.round(x0); x < x1; x++) {
    const t = (x + 0.5 - x0) / (x1 - x0), i = ((x % 7) + 7) % 7, end = y0 + deep(t) + [0, 1, 2, 0.6, 0, 1.6, 0.4][i], from = y0 + [1, 0, 0, 1, 0, 1, 0][i] + Math.abs(t - 0.5) ** 2 * 6
    for (let y = Math.round(from); y < end; y++) { const n = [3, 2, 1, 3, 2, 2, 1][(((x + (y >> 1)) % 7) + 7) % 7]; k.p.set(x, y, r[Math.max(0, Math.min(4, n + (y < from + 1.5 ? 1 : 0) - (y > end - 1.4 ? 1 : 0) - (t > 0.8 ? 1 : 0)))]) }
  }
}

const reaver = (c: Build): Build => {
  const she = c.sex === 'f', cape = { long: she ? 0.9 : 0.66, wide: she ? 4 : 3, ragged: true }
  return {
    ...c, hold: axe(she),
    art: {
      behind(k) { if (!k.s.back) caped(k, k.t.cape!, cape); plain.behind({ ...k, t: { ...k.t, cape: null } }) },
      leg(k, l) {
        if (she) { legged(k, l, JET, WINE, { up: 1.12, cuff: GOLD, w: 4.8 }); if (l.toe !== 'hidden' && !k.s.back) kneecap(k, l, GOLD, 1.5); return }
        legged(k, l, OX, PELT, { up: 0.66, cuff: FROST }); kneecap(k, l, SOOT, 2.6)
      },
      skirt(k) {
        const { p, s } = k, { cx, hip, turn, side, back } = s, m = cx + (back ? 0 : turn)
        if (she) {
          skirted(k, WINE, { long: 0.42, flare: 2, hem: GOLD, deep: 1, slit: true })
          for (const d of side ? [-3, 0] : [-6, -4, 4, 6]) p.rect(cx + d, hip + 1, 1, 1, GOLD[4])
          return
        }
        skirted(k, JET, { long: 0.4, flare: 1.8, hem: SOOT, deep: 1 })
        for (const d of side ? [-4, -1] : [-7, -5, 4, 6]) { p.rect(cx + d, hip + 1, 1, 1, STEELY[4]); p.rect(cx + d, hip + 3, 1, 1, STEELY[3]) }
        // A torn banner that was somebody's.
        if (back) return
        const x = side ? cx + 4 : m, end = hip + (s.aloft ? 4 : 8); for (let u = -3; u < 3; u++) p.rect(x + u, hip - 1, 1, Math.min(s.foot - 1, end + [0, 2, 1, 3, 1, 0][u + 3]) - hip + 1, RAG[u < -1 ? 3 : u < 1 ? 2 : 1])
      },
      trunk(k) {
        const { p, s } = k, { cx, top, hip, side, back, turn } = s, m = cx + turn
        if (she) {
          // A bodice of dark leather with boning, and a golden clasp at the waist.
          band(k, top, hip, (x, y) => { const [a, b] = k.span(y), t = (x + 0.5 - a) / (b - a), v = y - top; return v === 6 && !back ? GOLD[t < 0.4 ? 4 : t < 0.7 ? 3 : 1] : v < 6 ? JET[t < 0.28 ? 4 : t < 0.5 ? 3 : t < 0.8 ? 2 : 1] : !side && Math.abs(Math.abs(x + 0.5 - m) - 2.5) < 0.6 ? WINE[0] : WINE[t < 0.34 ? 3 : t < 0.7 ? 2 : 1] })
          if (!back) { if (side) p.rect(cx + 2, top, 3, 2, k.t.skin[2]); else { p.poly([[m - 4, top], [m + 4, top], [m, top + 4]], (x, y) => k.t.skin[x > m + 1 || y > top + 2 ? 1 : 2]); for (const y of [top + 8, top + 10]) p.rect(m - 1, y, 2, 1, GOLD[4]) } }
          belt(k, JET, GOLD)
          return
        }
        band(k, top, hip, scaled(k, SOOT, 3, 2))
        belt(k, OX, null, hip - 3, 3)
        if (!back) p.stamp(side ? cx + 2 : m - 3, hip - 4, ['.www.', 'wwwww', 'wkwkw', '.www.', '.w.w.'], { w: IVORY[3], k: INK })
      },
      arm(k, a) {
        const { s } = k
        sleeved(k, a, k.t.skin, { fore: she ? WINE : SOOT, cuff: she ? GOLD : STEELY, hand: she ? JET : undefined, w: she ? 3.6 : 5.8 })
        if (!she && (a.near || !s.side)) { const x = (a.elbow[0] + a.hand[0]) / 2, y = (a.elbow[1] + a.hand[1]) / 2, d = s.side ? -1 : Math.sign(a.o) || 1; spike(k, [[x + d * 1.5, y], [x + d * 4.6, y - 1.6]], 2, bright(STEELY)) }
      },
      mantle(k) {
        const { s } = k, { cx, top, sw, side, back, turn } = s
        if (back) caped(k, k.t.cape!, { ...cape, wide: she ? 3 : 2 })
        if (she) {
          // Plates on both shoulders under a collar of white fur.
          pauldrons(k, WINE, GOLD, 4, 3.6); shoulders(k, (x, y, out) => spike(k, [[x + out * 3, y - 2], [x + out * 6, y - 6]], 2.4, bright(GOLD)))
          if (side) fur(k, FROST, cx - 6, cx + 4, top - 2, () => 5); else if (back) fur(k, FROST, cx - sw - 1, cx + sw + 1, top - 2, () => 6); else fur(k, FROST, cx - sw, cx + sw, top - 1, t => (Math.abs(t - 0.5 - turn * 0.03) < 0.2 ? -9 : 5))
          return
        }
        if (side) fur(k, PELT, cx - 8, cx + 5, top - 2, () => 6); else if (back) fur(k, PELT, cx - sw - 2, cx + sw + 2, top - 2, t => 11 - Math.abs(t - 0.5) * 10); else fur(k, PELT, cx - sw - 1, cx + sw + 1, top - 1, t => (Math.abs(t - 0.5 - turn * 0.03) < 0.17 ? -9 : 4))
        pauldrons(k, SOOT, STEELY, 4.8, 4)
        shoulders(k, (x, y, out) => { for (const [u, v] of [[-3, -6], [0.5, -8], [4, -5]]) spike(k, [[x + out + u * (out || 1), y - 2], [x + out * 2 + u * 1.4 * (out || 1), y + v]], 2.6, bright(STEELY)) })
      },
      head(k) {
        plain.head(k)
        const { p, s, t } = k, { hx, hy, side, back, half, turn } = s, cx = hx + 8, ink = hex('#3a0f16'), soot = hex('#3c2630')
        if (she) {
          const horn = (x: number, d: number) => { spike(k, [[x, hy + 1], [x + d * 5, hy - 2], [x + d * 6, hy - 8], [x + d * 3, hy - 13]], 4, IVORY); limb(p, [x + d * 1.6, hy - 1.4], [x + d * 2.4, hy + 1.6], 1.4, 1.4, bright(GOLD), false) }
          p.rect(hx + (side ? 2 : 1), hy + 1, side ? 12 : 14, 1, tube(GOLD, hx, 16))
          if (side) horn(hx + 7, -1); else { horn(hx + 2, -1); horn(hx + 14 - (half ? 1 : 0), 1) }
          if (!back) gem(k, side ? hx + 13 : cx - 1 + turn, hy + 1, '#ff4a20')
          return
        }
        // An iron cap with horns that have seen use: dark at the root and pale at the point.
        const horn = (x: number, d: number) => { const pts: Pt[] = [[x, hy + 1], [x + d * 5, hy + 1], [x + d * 8, hy - 5], [x + d * 6, hy - 12]]; spike(k, pts, 5, ramp(hex('#8a7462'))); limb(p, [x + d * 7.7, hy - 6], pts[3], 2.4, 0.7, IVORY, false); if (!side) limb(p, [x + d * 2, hy - 1.6], [x + d * 2, hy + 3], 1.6, 1.6, SOOT, false) }
        if (!side) { horn(hx + 1, -1); horn(hx + 15 - (half ? 2 : 0), 1) }
        p.poly([[hx - 1, hy + 4], [hx, hy - 1], [cx - 4, hy - 4], [cx + 4, hy - 4], [hx + 16, hy - 1], [hx + (side ? 16 : 17), hy + 4]], globe(SOOT, cx, hy + 2, 10, 8, true)); p.rect(hx - 1, hy + 3, side ? 17 : 18, 2, tube(STEELY, hx - 1, 18)); for (let x = 1; x < 16; x += 3) p.set(hx + x, hy + 3, STEELY[4])
        if (side) horn(hx + 6, -1)
        if (back) return
        // War paint: red over the brow and a band of soot from temple to temple. Nothing of it is below the eyes, where it would be tears.
        stain(k, hx, hy + 5, 18, 5, (x, y, n) => (y < hy + 6 + ((x * 5) % 3 ? 0 : 1) ? (n > 1 ? GORE : mix(GORE, INK, 0.35)) : n > 1 ? soot : INK))
        p.part = PART.eye
        if (!s.sore) for (const [x, w] of side ? [[hx + 11, 3]] : [[hx + 3 + turn, 3], [hx + 10 + turn, half ? 2 : 3]]) { p.rect(x, hy + 8, w, 1, INK); p.rect(x, hy + 9, w, 1, FLAME); p.set(x + (x > cx + turn ? 0 : w - 1), hy + 9, SPARK) }
        p.part = PART.face
        // Under them is plain skin, and no part of the eye.
        stain(k, hx, hy + 10, 18, 1, (_x, _y, n) => t.skin[n])
        // What somebody's blade once left: a cut from the brow over the nose, and one along the jaw.
        const pale = mix(t.skin[4], hex('#ffb0a0'), 0.4)
        if (side) { p.set(hx + 14, hy + 5, pale); p.set(hx + 14, hy + 6, pale); for (const [a, b] of [[7, 10], [8, 11], [8, 12], [9, 13], [9, 14]]) { p.set(hx + a, hy + b, pale); p.set(hx + a - 1, hy + b, t.skin[0]) } }
        else for (const [a, b] of [[10, 5], [9, 6], [9, 7], [8, 8], [8, 9], [7, 10], [7, 11], [6, 12]]) { p.set(hx + a + turn, hy + b, pale); p.set(hx + a + turn + 1, hy + b, b < 10 ? INK : t.skin[0]) }
        // A sneer.
        if (side) { p.rect(hx + 12, hy + 13, 4, 1, ink); p.set(hx + 11, hy + 14, ink); p.rect(hx + 13, hy + 13, 2, 1, IVORY[4]) } else { const x = cx + turn; p.rect(x - 3, hy + 13, 6, 1, ink); p.set(x - 4, hy + 14, ink); p.set(x + 2, hy + 12, ink); p.set(x + 3, hy + 12, ink); p.set(x, hy + 13, IVORY[4]); p.set(x + 1, hy + 13, IVORY[4]); p.set(x + 2, hy + 13, IVORY[4]) }
        p.part = PART.rest
        // Two plaits from the chin, with a ring on each.
        for (const d of side ? [0] : [-1, 1]) { const x = side ? hx + 12 : cx + turn + (d < 0 ? -3 : 1); p.rect(x, hy + 15, 2, 7, (a, b) => t.hair[(b - hy) % 3 === 0 ? 0 : a === x ? 4 : 2]); p.rect(x, hy + 20, 2, 1, IVORY[4]) }
      },
    },
  }
}

export const RED: [Calling, Calling] = [
  {
    name: 'Dragonguard', line: 'Sworn to a dragon, who has never once asked for anything.',
    man: dragonguard(dress('#dca074', '#9a4a20', '#c22a20', '#e6ae3c', '#4a2a34', 'folk', { locks: 'short', beard: true, face: { eyes: hex('#3f8a5a'), brow: 'level', mouth: 'smile', jaw: 'square' } })),
    woman: dragonguard(dress('#b87850', '#4c2634', '#c22a20', '#e6ae3c', '#4a2a34', 'folk', { sex: 'f', locks: 'plait', band: hex('#e6ae3c'), lips: hex('#b0483a'), face: { eyes: hex('#e09a28'), brow: 'level', mouth: 'smile' } })),
  },
  {
    name: 'Reaver', line: 'Was asked to leave the last three towns, and took the gates along.',
    man: reaver(dress('#c69c84', '#2c1c1e', '#3a2a30', '#8a6a5a', '#4a2f28', 'folk', { locks: 'long', cape: hex('#54505a'), wide: 1, face: { eyes: FLAME, brow: 'fierce', mouth: 'scowl', jaw: 'square', lids: 'narrow', lined: true } })),
    woman: reaver(dress('#dca67e', '#c8301a', '#74182a', '#e6ae3c', '#3a2a30', 'folk', { sex: 'f', cape: hex('#4a2036'), locks: 'mane', lips: hex('#7a1230'), face: { eyes: hex('#f0a020'), brow: 'fierce', mouth: 'lips', lids: 'sultry', shade: hex('#7a2f3c') } })),
  },
]
