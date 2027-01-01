import type { Hat } from '../../world/people.ts'
import { hex, mix, type RGB } from '../pixels.ts'
import type { Build, Face, View } from './build.ts'
import { beard, bones, faceOf, head as skull } from './face.ts'
import { behind as tresses, cap, CUTS, hair } from './hair.ts'
import { heldOf, lineOf } from './held.ts'
import { type Arm, type Leg, SPRITE_H, SPRITE_W, type Stance, stance } from './stance.ts'
import { bent, dim, drape, flesh, globe, limb, metal, PART, Pen, plate, type Pt, type Ramp, ramp, tube } from './pen.ts'

// The painter: somebody described (build.ts) in a stance (stance.ts), part by part from the back to the front. Every part
// can be painted otherwise by a build that brings its own (Build.art), which may call on the plain one here for a start.

/** What every part is painted with. */
export interface Kit {
  p: Pen
  c: Build
  s: Stance
  f: Face
  /** The colors, each in five tones. */
  t: { skin: Ramp; hair: Ramp; body: Ramp; trim: Ramp; legs: Ramp; boots: Ramp; gloves: Ramp | null; cape: Ramp | null }
  band: Ramp
  /** Where the body begins and ends in a row, from the shoulders down to the hips. */
  span(y: number): [number, number]
}

export interface Parts {
  /** Under everything: a cape seen from before, wings, hair that hangs down the back. */
  behind(k: Kit): void
  leg(k: Kit, l: Leg): void
  /** What falls from the waist over the legs. */
  skirt(k: Kit): void
  /** Chest, belly and belt. */
  trunk(k: Kit): void
  /** One arm and its hand. */
  arm(k: Kit, a: Arm): void
  /** What lies over the shoulders and the arms: a collar, a pauldron, a cape seen from behind. */
  mantle(k: Kit): void
  /** Face, hair and hat. */
  head(k: Kit): void
}

const LEATHER = ramp(hex('#7a5a3a')), STRAP = ramp(hex('#5a4028')), CANVAS = ramp(hex('#b8a888')), INK = hex('#1d1426'), WHITE = hex('#ffffff')

/** How far to each side of the middle somebody goes, a row at a time from the shoulders: a man, a woman, and either from the side, behind and before. */
const FRONT = { m: [5.5, 7.5, 8, 8, 8, 8, 7.5, 7.5, 7, 7, 7, 7, 7.5, 7.5], f: [4.5, 6.5, 7, 7, 7, 7, 6, 5.5, 5, 5, 5.5, 6.5, 7, 7.5], c: [5, 6.5, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7] }
const BEHIND = { m: [3.5, 5, 5.5, 5.5, 5.5, 5.5, 5, 5, 4.5, 4.5, 4.5, 5, 5, 5], f: [3.5, 4.5, 5, 5, 4.5, 4, 3.5, 3.5, 3.5, 4, 5, 5.5, 6, 6], c: [4, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5] }
const BEFORE = { m: [3.5, 5, 5.5, 6, 6, 6, 5.5, 5.5, 5, 5, 5, 5, 5, 5], f: [3.5, 4.5, 5.5, 6.5, 7, 6.5, 5, 4.5, 4, 4, 4, 4.5, 4.5, 4.5], c: [4, 5, 5, 5, 5, 5.5, 5.5, 5.5, 5.5, 5, 5, 5, 5, 5] }

/** Somebody ready to be painted. */
export function kit(c: Build, view: View, step: number, far: boolean, reach: boolean, by = 0, watched = false): Kit {
  const s = stance(c, view, step, far, reach, heldOf(c.hold), heldOf(c.also)), p = new Pen(SPRITE_W, SPRITE_H)
  if (watched) p.seen = new Uint8Array(SPRITE_W * SPRITE_H)
  const kind = c.sex === 'f' ? 'f' : c.child || c.short ? 'c' : 'm', wide = (c.wide ?? 0) * 1.5
  const at = (all: number[], y: number) => all[Math.max(0, Math.min(13, Math.round(((y - s.top) / (s.hip + 1 - s.top)) * 13)))]
  return {
    p, c, s, f: faceOf(c, by),
    t: { skin: flesh(c.skin), hair: ramp(c.hair), body: ramp(c.body), trim: ramp(c.trim), legs: ramp(c.legs), boots: ramp(c.boots ?? [c.legs[0] * 0.62, c.legs[1] * 0.56, c.legs[2] * 0.54]), gloves: c.gloves ? ramp(c.gloves) : null, cape: c.cape ? ramp(c.cape) : null },
    band: ramp(c.band ?? c.trim),
    span: y => {
      const l = s.side ? at(BEHIND[kind], y) : at(FRONT[kind], y), r = s.side ? at(BEFORE[kind], y) : l, by = s.half ? 0.93 : 1
      // Half turned, a chest shows a little of its profile.
      const more = s.half ? (at(BEFORE[kind], y) - 5) * 0.5 * (s.back ? -0.4 : 1) : 0
      return [Math.round(s.cx - l * by - wide), Math.round(s.cx + r * by + wide + Math.max(0, more))]
    },
  }
}

/** Fills the body between two rows as far as it goes, or so much more or less on each side. */
export function band(k: Kit, from: number, to: number, f: RGB | ((x: number, y: number) => RGB | null), more = 0) {
  for (let y = Math.round(from); y < to; y++) { const [a, b] = k.span(y); k.p.rect(a - more, y, b - a + more * 2, 1, f) }
}
/** Cloth over the body, round it and with a few folds that gather at the waist. */
export function clothed(k: Kit, r: Ramp) {
  const { s } = k
  return (x: number, y: number): RGB => {
    const [a, b] = k.span(y), t = (x + 0.5 - a) / (b - a), low = (y - s.top) / (s.hip - s.top)
    let n = t < 0.16 ? 3 : t < 0.74 ? 2 : t < 0.95 ? 1 : 0
    if (low > 0.5 && low < 0.85 && !s.side) { const i = Math.round((x - s.cx) * (1.25 - low * 0.5)); if (i === -4 || i === 3) n = Math.max(0, n - 1); if (i === -5 || i === 2) n = Math.min(3, n + 1) }
    if (s.side && low > 0.45 && Math.abs(x - y * 0.5 - s.cx + s.top * 0.5 + 1) < 0.8) n = Math.max(0, n - 1)
    if (bosom(k, x, y)) n = Math.max(0, n - 1)
    return r[n]
  }
}
/** The shade under a woman's bosom. */
export const bosom = ({ c, s }: Kit, x: number, y: number): boolean => { if (c.sex !== 'f' || c.child || s.back) return false; const v = y - s.top; return s.side ? v === 7 && x > s.cx + 2 : (v === 6 && Math.abs(Math.abs(x + 0.5 - s.cx - s.turn) - 3.5) < 1.6) || (v === 5 && Math.abs(Math.abs(x + 0.5 - s.cx - s.turn) - 3) > 2.4 && Math.abs(x + 0.5 - s.cx - s.turn) > 5) }
/** Plate armor over the body: a breastplate with a ridge down the middle, that ends so far down. */
export function plated(k: Kit, r: Ramp) {
  const { s } = k, m = s.cx + (s.half ? (s.back ? -2 : 2) : 0)
  return (x: number, y: number): RGB => {
    const [a, b] = k.span(y)
    if (s.side) return plate(r, a, b - a)(x, y)
    const t = (x + 0.5 - a) / (b - a), v = (y - s.top) / (s.hip - s.top)
    if (bosom(k, x, y)) return r[1]
    return x === m && v < 0.7 ? r[1] : t < 0.1 ? r[2] : t < 0.3 && v < 0.5 ? r[4] : t < 0.45 ? r[3] : x < m ? r[2] : t < 0.62 && v < 0.45 ? r[3] : t < 0.86 ? r[2] : r[1]
  }
}
/** Rows of scales or rings, each with its lower edge in the shade. */
export const scaled = (k: Kit, r: Ramp, w = 4, h = 3) => (x: number, y: number): RGB => {
  const row = Math.floor((y - k.s.top + 60) / h), u = (((x - k.s.cx + (row % 2 ? w / 2 : 0)) % w) + w) % w, v = (y - k.s.top + 60) % h, [a, b] = k.span(y), t = (x - a) / (b - a)
  const n = v === h - 1 ? (u === 0 ? 0 : 1) : u === 0 ? 1 : v === 0 && u < w - 1 ? 3 : 2
  return r[Math.max(0, n - (t > 0.72 ? 1 : 0))]
}
/** A belt with its buckle, over the hips. */
export function belt(k: Kit, r: Ramp, buckle: Ramp | null, y = k.s.hip - 2, h = 2) {
  const { s, p } = k
  band(k, y, y + h, (x, v) => { const [a, b] = k.span(v), t = (x - a) / (b - a); return r[t < 0.25 ? 3 : t < 0.7 ? 2 : 1] })
  if (buckle && !s.back) { const x = s.side ? s.cx + 3 : s.cx - 2 + s.turn; if (s.side) { p.rect(x, y - 1, 2, h + 1, buckle[3]); return } p.rect(x, y - 1, 4, h + 1, buckle[2]); p.rect(x, y - 1, 3, 1, buckle[4]); p.rect(x + 1, y, 2, h - 1, r[0]) }
}

/** Cloth from the waist over the legs, going as wide as they do: long is how far it goes, from the hip at 0 to the ground at 1; flare how far it stands out at the hem; and slit lets a leg be seen in front. */
export function skirted(k: Kit, r: Ramp, o: { long: number; flare?: number; hem?: Ramp | null; deep?: number; from?: number; fine?: boolean; slit?: boolean }) {
  const { p, s } = k, from = o.from ?? s.hip - 2, full = s.foot - s.hip, flare = o.flare ?? 1.5
  let end = s.hip + full * o.long * (s.aloft ? 0.8 : 1)
  if (s.sat) end = Math.min(end, s.foot - 1)
  const [a0, b0] = k.span(Math.min(from, s.hip)), at = (l: Leg, y: number): number => (y < l.knee[1] ? l.hip[0] + ((l.knee[0] - l.hip[0]) * (y - l.hip[1])) / Math.max(1, l.knee[1] - l.hip[1]) : l.knee[0] + ((l.ankle[0] - l.knee[0]) * (y - l.knee[1])) / Math.max(1, l.ankle[1] - l.knee[1]))
  // Legs that are flung high push it out to where their knees are, and no farther than cloth goes.
  const xs = s.legs.map(l => (l.ankle[1] < end - 6 ? l.knee[0] : at(l, end - 1))), a1 = Math.max(s.cx - 15, Math.min(a0 - flare, ...xs.map(x => x - 3.2 - flare * 0.4))), b1 = Math.min(s.cx + 15, Math.max(b0 + flare, ...xs.map(x => x + 3.2 + flare * 0.4)))
  const t = (y: number) => Math.max(0, Math.min(1, (y - from) / Math.max(1, end - from))) ** 0.8, left = (y: number) => a0 + (a1 - a0) * t(y), right = (y: number) => b0 + (b1 - b0) * t(y)
  const f = drape(r, left, right, from + 2, o.fine), deep = o.deep ?? 2, hem = o.hem ? drape(o.hem, left, right, 0) : null
  // The hem is round: lowest in the middle, and it swings with the walk.
  const low = (x: number) => end - Math.abs((x + 0.5 - (a1 + b1) / 2) / ((b1 - a1) / 2)) ** 2 * (s.side ? 1 : 1.6) + (s.swing ? (x > s.cx ? s.swing : -s.swing) * 0.5 : 0)
  for (let y = Math.round(from); y <= end + 1; y++) for (let x = Math.round(left(y)); x < right(y) - 0.4; x++) {
    const e = low(x)
    if (y > e) continue
    if (o.slit && !s.back && Math.abs(x + 0.5 - s.cx - s.turn * 1.5 - (s.side ? 3 : 0)) < (y - from - 3) * 0.3) continue
    p.set(x, y, hem && y > e - deep ? hem(x, y) : y > e - 1 && !hem ? r[0] : f(x, y))
  }
}

/** A cape, seen from behind or from before, where what shows of it is its lining. */
export function caped(k: Kit, r: Ramp, o: { long?: number; wide?: number; lining?: Ramp; hem?: Ramp; ragged?: boolean } = {}) {
  const { p, s } = k, end = s.top + (s.foot - s.top) * (o.long ?? 0.72) - (s.aloft ? 5 : 0), w = s.sw + (o.wide ?? 3), blow = (s.aloft ? 5 : Math.abs(s.swing) * 2)
  const rag = (x: number) => (o.ragged ? [0, 2, 3, 1, 0, 1, 3, 2, 1][((x % 9) + 9) % 9] : 0)
  const fill = (left: (y: number) => number, right: (y: number) => number, c: Ramp) => { const f = drape(c, left, right, s.top + 3), hem = o.hem ? drape(o.hem, left, right, 0) : null; for (let y = s.top; y < end; y++) for (let x = Math.round(left(y)); x < right(y); x++) { const e = end - rag(x); if (y < e) p.set(x, y, hem && y >= e - 2 ? hem(x, y) : f(x, y)) } }
  const t = (y: number) => (y - s.top) / (end - s.top)
  if (s.side) fill(y => s.cx - 4 - (4 + (o.wide ?? 3) * 0.5 + blow) * t(y) ** 0.8, y => s.cx + 1 - t(y) * (s.aloft ? 5 : 1), r)
  else if (s.back) fill(y => s.cx - (s.sw - 1) - (w - s.sw + 2) * t(y) - (s.half ? blow * t(y) : -s.swing * t(y)) - (s.half ? 1 : 0), y => s.cx + (s.sw - 1) + (w - s.sw + 2) * t(y) - (s.half ? 3 : -s.swing * t(y)), r)
  else fill(y => s.cx - s.sw - (w - s.sw + 1.5) * t(y) - (s.half ? blow * t(y) : -s.swing * t(y)), y => s.cx + s.sw + (w - s.sw + 1.5) * t(y) - (s.half ? 3 : -s.swing * t(y)), o.lining ?? dim(r))
}

/** A leg in cloth of one sort and a boot of another, that comes so far up the shin. */
export function legged(k: Kit, l: Leg, cloth: Ramp, boot: Ramp, o: { up?: number; w?: number; cuff?: Ramp | null } = {}) {
  const { p, s } = k, a = l.near || !(s.side || s.half) ? cloth : dim(cloth), b = l.near || !(s.side || s.half) ? boot : dim(boot), w = o.w ?? (k.c.sex === 'f' ? 5 : 6) + Math.min(1, k.c.wide ?? 0), up = o.up ?? 0.5
  if (l.toe === 'hidden' && !s.sat) { limb(p, l.hip, [l.knee[0], l.hip[1] + 5], w, w - 0.6, a); p.rect(l.knee[0] - 2, l.hip[1] + 5, 3, 1, a[3]); return }
  const mid: Pt = [l.ankle[0] + (l.knee[0] - l.ankle[0]) * up, l.ankle[1] + (l.knee[1] - l.ankle[1]) * up]
  bent(p, l.hip, l.knee, l.ankle, [w, w - 0.6, w - 1.2], a)
  limb(p, mid, l.ankle, w - 0.4, w - 1, b)
  if (o.cuff !== null) { const c = o.cuff ?? b, n = Math.round(mid[1]); if (Math.abs(l.knee[0] - l.ankle[0]) < 4) p.rect(Math.round(mid[0] - w / 2), n - 1, Math.round(w), 1, c[3]) }
  foot(k, l, b)
}
/** The foot alone. */
export function foot(k: Kit, l: Leg, r: Ramp) {
  const { p, s } = k, x = Math.round(l.ankle[0]), y = Math.round(l.ankle[1])
  switch (l.toe) {
    case 'right': p.rect(x - 2, y, 5, 1, r[2]); p.rect(x - 3, y + 1, 8, 1, r[2]); p.rect(x - 2, y, 2, 1, r[3]); p.rect(x + 2, y + 1, 2, 1, r[3]); p.rect(x - 3, y + 2, 9, 1, r[0]); break
    case 'front': p.rect(x - 2, y, 5, 1, r[2]); p.rect(x - 3, y + 1, 6, 2, r[2]); p.rect(x - 2, y + 1, 2, 1, r[4]); p.rect(x + 2, y, 1, 3, r[1]); p.rect(x - 3, y + 2, 6, 1, r[0]); break
    case 'back': p.rect(x - 2, y, 5, 2, r[1]); p.rect(x - 2, y, 2, 2, r[2]); p.rect(x - 2, y + 2, 5, 1, r[0]); break
    case 'down': limb(p, [x, y], [x - 1, y + 3], 4.4, 3, r); p.rect(x - 3, y + 1, 1, 4, r[0]); break
    case 'up': limb(p, [x + 1, y + 1], [x + 2.5, y - 3], 4.4, 3.4, r); p.line(x + 3, y + 2, x + 4, y - 4, r[0]); break
    case 'sole': case 'hidden': p.ellipse(x + 0.5, y + 1, 3, 3.4, globe([r[0], r[0], r[1], r[2], r[3]], x, y, 3, 3.4)); if (!s.back) p.rect(x - 1, y + 2, 3, 1, r[0]); break
  }
}

/** An arm in a sleeve, and the hand; cuff is a band about the wrist, and bare how much of the forearm the sleeve leaves. */
export function sleeved(k: Kit, a: Arm, cloth: Ramp, o: { w?: number; cuff?: Ramp | null; bare?: number; fore?: Ramp; hand?: Ramp } = {}) {
  const { p, s, t } = k, far = !a.near && (s.side || s.half), r = far ? dim(cloth) : cloth, skin = o.hand ?? t.gloves ?? t.skin, w = o.w ?? (k.c.sex === 'f' ? 4 : 5) - (k.c.child ? 0.6 : 0)
  const wrist: Pt = [a.hand[0] + (a.elbow[0] - a.hand[0]) * 0.22, a.hand[1] + (a.elbow[1] - a.hand[1]) * 0.22], end: Pt = o.bare ? [a.elbow[0] + (wrist[0] - a.elbow[0]) * (1 - o.bare), a.elbow[1] + (wrist[1] - a.elbow[1]) * (1 - o.bare)] : wrist
  if (o.bare) limb(p, a.elbow, wrist, w - 1, w - 1.4, far ? dim(skin) : skin)
  bent(p, a.shoulder, a.elbow, end, [w, w - 0.4, w - 0.8], r)
  if (o.fore) limb(p, a.elbow, wrist, w, w - 0.4, far ? dim(o.fore) : o.fore)
  if (o.cuff) limb(p, wrist, [wrist[0] + (a.hand[0] - wrist[0]) * 0.3, wrist[1] + (a.hand[1] - wrist[1]) * 0.3], w, w, far ? dim(o.cuff) : o.cuff)
  hand(k, a, far ? dim(skin) : skin)
}
export function hand(k: Kit, a: Arm, r: Ramp) {
  const { p } = k, x = Math.round(a.hand[0]), y = Math.round(a.hand[1]), n = a.out ? 6 : 4, c = n / 2
  limb(p, [x, y], [x, y + 0.01], n + 0.3, n + 0.3, r)
  if (a.out) { p.rect(x - 1, y - 1, 2, 2, r[1]); p.rect(x - c, y - c - 1, 1, 2, r[2]); p.rect(x + c - 1, y - c - 1, 1, 2, r[1]) } else p.set(x - 1, y, r[3])
}

/** What somebody holds, in its hand. */
export function grip(k: Kit, a: Arm, which: Build['hold']) {
  const h = heldOf(which)
  if (!h) return
  const { p, s, c } = k
  p.part = PART.held
  h.paint(p, lineOf(a.hand, a.aim), { c, tail: Math.min(24, Math.max(6, s.foot - Math.round(a.hand[1]))), flip: a.aim[0] >= 0 ? 1 : -1, step: s.step })
  p.part = PART.rest
}

/** The usual way of painting each part. */
export const plain: Parts = {
  behind(k) {
    const { s, t, c } = k
    if (t.cape && !s.back) caped(k, t.cape)
    if (c.pack && !s.back) { if (s.side) pack(k, s.cx - 13, 11) }
    if (!s.looks && c.head === 'folk' && !s.turned) tresses({ ...k, s: { ...s, back: s.looks } })
  },
  leg(k, l) { legged(k, l, k.t.legs, k.t.boots) },
  skirt(k) {
    const { c, t, s } = k
    if (c.robe) skirted(k, t.body, { long: 0.86, flare: 1.5, hem: t.trim, from: s.hip - 3 })
    else if (c.skirt) skirted(k, t.body, { long: 0.48, flare: 2, hem: t.trim, deep: 1 })
    else skirted(k, t.body, { long: 0.2, flare: 0.4 })
  },
  trunk(k) {
    const { p, c, s, t } = k, { cx, top, hip, side, back, turn } = s
    band(k, top, hip, clothed(k, t.body))
    if (c.cut === 'stripes') for (let y = top + 2; y < hip - 2; y += 4) band(k, y, y + 2, clothed(k, t.trim))
    if (c.cut === 'sash' && !side) { const d = back ? -1 : 1; p.poly([[cx - 8 * d, top + 1], [cx - 4 * d, top], [cx + 7 * d, hip - 4], [cx + 7 * d, hip - 1]], (x, y) => { const [a, b] = k.span(y); return x < a || x >= b ? null : t.trim[(x + y) % 5 === 0 ? 1 : x < cx - 2 ? 3 : 2] }) }
    if (c.cut === 'vest' && !back) {
      const v = tube(t.trim, cx - 8, 16)
      band(k, top, hip - 1, (x, y) => { const m = cx + turn + (side ? 5 : 0), open = 1.4 + Math.max(0, 5 - (y - top)) * 0.55; return Math.abs(x + 0.5 - m) < open ? null : v(x, y) })
      if (!side) for (const y of [top + 6, top + 9]) p.set(cx + turn - 3, y, t.trim[4])
    }
    // A collar, open at the throat.
    if (!back && c.cut !== 'vest') { if (side) p.rect(cx + 2, top, 3, 2, t.trim[2]); else { p.poly([[cx - 4 + turn, top], [cx + 4 + turn, top], [cx + turn, top + 4]], t.trim[2]); p.poly([[cx - 2 + turn, top], [cx + 2 + turn, top], [cx + turn, top + 2.4]], t.skin[1]); p.set(cx - 4 + turn, top, t.trim[3]) } }
    belt(k, c.cut === 'vest' || c.cut === 'sash' ? STRAP : t.trim, metal(hex('#d0a850')))
    if (c.apron) {
      const a = ramp(c.apron)
      if (back) { band(k, hip - 4, hip - 2, () => a[2]); p.rect(cx - 2, hip - 5, 5, 3, a[3]); p.rect(cx - 3, hip - 2, 2, 6, a[2]); p.rect(cx + 2, hip - 2, 2, 5, a[1]) }
      else { const x0 = side ? cx - 1 : cx - 5 + turn, x1 = side ? cx + 7 : cx + 6 + turn; p.poly([[x0, top + 3], [x1 - 1, top + 3], [x1, hip + 5], [x1 - 1, hip + 7], [x0 - 1, hip + 7], [x0 - 1, hip]], drape(a, () => x0 - 1, () => x1 + 1, hip - 1)); band(k, hip - 3, hip - 1, x => (x < x0 ? a[2] : null)); if (!side) { p.rect(cx - 3 + turn, hip + 1, 7, 1, a[1]); p.rect(cx - 5 + turn, top, 2, 3, a[2]); p.rect(cx + 4 + turn, top, 2, 3, a[1]) } }
    }
    if (c.pack && !back) { if (!side) for (const x of [cx - 6, cx + 4 + turn]) { p.rect(x, top, 2, hip - top - 3, STRAP[2]); p.rect(x, top, 1, hip - top - 3, STRAP[3]) } else p.rect(cx - 3, top + 1, 2, 7, STRAP[2]) }
  },
  arm(k, a) { const { c, t } = k; sleeved(k, a, t.body, { cuff: c.robe || c.cut === 'sash' ? t.trim : null, bare: c.cut === 'vest' || c.apron ? 0.7 : 0, w: c.robe ? 5.4 : undefined }) },
  mantle(k) {
    const { p, s, t, c } = k
    if (t.cape) {
      if (s.back) caped(k, t.cape)
      else if (s.side) p.poly([[s.cx - 5, s.top], [s.cx + 4, s.top], [s.cx + 5, s.top + 3], [s.cx - 6, s.top + 4]], tube(t.cape, s.cx - 6, 11))
      else for (const d of [-1, 1]) p.poly([[s.cx + d * 2, s.top], [s.cx + d * (s.sw + 1), s.top + 1], [s.cx + d * (s.sw + 1), s.top + 4], [s.cx + d * (s.sw - 3), s.top + 3]], t.cape[d < 0 ? 3 : 1])
      if (!s.back) { const x = s.side ? s.cx + 3 : s.cx - 1 + s.turn; p.rect(x, s.top + 1, 2, 2, metal(c.trim)[4]); p.rect(x + 1, s.top + 2, 1, 1, metal(c.trim)[1]) }
    }
    if (c.pack && s.back) pack(k, s.cx - 8 - (s.half ? 1 : 0), 16)
  },
  head(k) {
    const { p, c, s, t } = k, { hx, hy, side, back } = s, cover = t.cape ?? t.body
    if (c.head === 'skull') { bones(k); return }
    skull(k)
    switch (c.head) {
      case 'bald': p.rect(hx + 4, hy + 1, 4, 2, t.skin[4]); if (c.hair !== c.skin && !back) p.rect(hx + (side ? 6 : 5), hy - 1, 6, 2, t.hair[2]); break
      case 'hair': hair(k); break
      case 'hood': if (c.locks) hair(k); hood(k, cover); break
      case 'helm': helm(k, metal(c.hair)); break
      case 'hat': cap(k, CUTS.short, k.f.brow === 'none' ? t.skin : t.hair); wizard(k, t.hair, t.trim); break
      case 'fin': fin(k); break
      case 'ears': ears(k); break
      case 'folk': hair(k); if (c.beard && !back) beard(k, c.whiskers); if (c.hat) hatted(k, c.hat, ramp(c.hatColor ?? c.trim)); break
    }
    if (c.beard && c.head !== 'folk' && !back) beard(k, c.whiskers)
  },
}

function pack(k: Kit, x: number, w: number) {
  const { p, s } = k, y = s.top
  p.rect(x + 1, y - 4, w - 2, 4, tube(CANVAS, x, w)); p.rect(x + 3, y - 4, 1, 4, CANVAS[1]); p.rect(x + w - 4, y - 4, 1, 4, CANVAS[0])
  p.rect(x, y, w, 12, tube(LEATHER, x, w)); p.rect(x, y + 5, w, 1, LEATHER[0]); p.rect(x + 2, y + 5, 2, 3, metal(hex('#d0a850'))[3]); if (w > 12) p.rect(x + w - 4, y + 5, 2, 3, metal(hex('#d0a850'))[2])
}

/** A hood over the head, with a dark edge about the face, that falls on the shoulders. */
export function hood(k: Kit, r: Ramp, peak = 2) {
  const { p, s } = k, { hx, hy, side, back, half, turn } = s, cx = hx + 8
  const f = globe(r, cx, hy + 6, 10, 12)
  if (back) { p.poly([[cx - 3, hy - 3 - peak * 0.5], [cx + 3, hy - 3 - peak * 0.5], [cx + 9, hy + 3], [cx + 9.5, hy + 12], [cx + 6, hy + 18], [cx - 6, hy + 18], [cx - 9.5, hy + 12], [cx - 9, hy + 3]], f); p.line(cx, hy, cx, hy + 15, r[1]); if (half) p.rect(cx + 6, hy + 5, 2, 8, k.t.skin[1]); return }
  const face = (x: number, y: number) => (side ? x + 0.5 > hx + 9.5 - Math.max(0, y - hy - 10) * 0.6 && y >= hy + 4 && y < hy + 16 : ((x + 0.5 - cx - turn) / 6.8) ** 2 + ((y + 0.5 - hy - 9.5) / 7) ** 2 < 1)
  const rim = (x: number, y: number) => face(x, y) || face(x + 1, y) || face(x - 1, y) || face(x, y + 1)
  p.poly(side ? [[cx - 6, hy - 2], [cx - 9 - peak, hy + 1], [cx - 10, hy + 9], [cx - 8, hy + 18], [cx + 3, hy + 18], [cx + 6, hy + 5], [cx + 8, hy + 3], [cx + 5, hy - 2], [cx, hy - 3]] : [[cx - 3 + turn, hy - 3 - peak * 0.5], [cx + 3 + turn, hy - 3 - peak * 0.5], [cx + 9, hy + 3], [cx + 9.5, hy + 12], [cx + 7, hy + 18], [cx - 7, hy + 18], [cx - 9.5, hy + 12], [cx - 9, hy + 3]], (x, y) => (face(x, y) ? null : rim(x, y) ? r[0] : f(x, y)))
  // The brow is in its shadow.
  for (let x = hx; x < hx + 16; x++) if (face(x, hy + 4)) p.set(x, hy + 4, k.t.skin[0])
}

/** A closed helm with a slit to look through, and something on top. */
export function helm(k: Kit, r: Ramp) {
  const { p, s, t, f } = k, { hx, hy, side, back, turn } = s, cx = hx + 8, crest = t.trim
  p.poly([[cx - 1, hy - 7], [cx + 2, hy - 7], [cx + 3, hy], [cx - 2, hy]], tube(crest, cx - 2, 5)); if (side) p.poly([[cx - 2, hy - 7], [cx - 9, hy - 5], [cx - 11, hy + 3], [cx - 6, hy - 1]], crest[1])
  p.ellipse(cx, hy + 6, 9, 9, globe(r, cx, hy + 6, 9, 9, true)); p.rect(hx - 1, hy + 6, 18, 6, plate(r, hx - 1, 18)); p.poly([[hx, hy + 12], [hx + 16, hy + 12], [hx + 13, hy + 16], [hx + 3, hy + 16]], plate(r, hx, 16))
  p.rect(hx - 1, hy + 5, 18, 1, r[4]); p.rect(cx - 1 + turn, hy - 2, 2, 8, r[1])
  if (back) return
  p.part = PART.eye
  const a = side ? hx + 9 : hx + 2 + turn, w = side ? 8 : 12
  p.rect(a, hy + 7, w, 3, INK)
  for (const x of side ? [hx + 13] : [hx + 4 + turn, hx + 10 + turn]) { if (f.lids === 'glow') p.rect(x - 1, hy + 7, 3, 2, f.eyes); p.rect(x, hy + 8, 2, 1, f.lids === 'glow' ? mix(f.eyes, WHITE, 0.6) : WHITE) }
  p.part = PART.face
  if (!side) { p.rect(cx - 1 + turn, hy + 7, 2, 8, r[1]); p.rect(cx - 1 + turn, hy + 7, 1, 8, r[3]) }
  for (let i = 0; i < 3; i++) p.rect((side ? hx + 11 : cx + 3 + turn) + i * 2, hy + 12, 1, 2, r[0])
  p.part = PART.rest
}

/** A tall hat with a brim, whose point is bent. */
export function wizard(k: Kit, r: Ramp, trim: Ramp) {
  const { p, s } = k, { hx, hy, turn } = s, cx = hx + 8
  p.poly([[cx - 8, hy + 1], [cx + 8, hy + 1], [cx + 3, hy - 9], [cx - 1, hy - 13], [cx - 7, hy - 12], [cx - 4, hy - 8]], globe(r, cx - 1, hy - 3, 8, 11)); p.line(cx - 4, hy - 8, cx + 1, hy - 7, r[1])
  p.rect(cx - 8, hy - 1, 16, 2, tube(trim, cx - 8, 16)); p.ellipse(cx + turn * 0.5, hy + 2, 12, 2, (x, y) => (y < hy + 1.5 ? r[3] : x > cx + 5 ? r[0] : r[1])); if (!s.back) p.rect(cx - 2 + turn, hy - 2, 3, 3, metal(hex('#dcaa3c'))[3])
}

function fin(k: Kit) {
  const { p, s, t } = k, { hx, hy, side, back } = s, cx = hx + 8, r = t.hair
  p.rect(hx + 1, hy, 14, 3, globe(r, cx, hy + 3, 8, 6))
  if (side) p.poly([[cx + 5, hy + 1], [cx + 1, hy - 8], [cx - 4, hy - 6], [cx - 7, hy], [cx - 10, hy + 3], [cx - 8, hy + 9], [cx - 6, hy + 3]], (x, y) => ((x + y) % 3 ? r[2] : r[1])); else { p.poly([[cx - 2, hy + 2], [cx + 2, hy + 2], [cx + 1, hy - 8], [cx - 1, hy - 8]], tube(r, cx - 2, 4)); if (back) p.rect(cx - 1, hy + 2, 2, 11, r[1]) }
  // Where a person has ears.
  for (const d of side ? [0] : [-1, 1]) { const x = side ? hx + 5 : d < 0 ? hx : hx + 16; const e = side ? -1 : d; p.poly([[x, hy + 6], [x + e * 5, hy + 4], [x + e * 4, hy + 8], [x + e * 5, hy + 11], [x, hy + 11]], (_, v) => (v % 2 ? r[2] : r[3])) }
}

function ears(k: Kit) {
  const { p, s, c, t } = k, { hx, hy, side } = s
  if (c.hair !== c.skin && c.hair.some((n, i) => n !== c.skin[i])) cap(k, CUTS.swept)
  const one = (x: number, d: number, r: Ramp) => { p.poly([[x, hy + 6], [x + d * 5, hy + 3], [x + d * 8, hy + 1], [x + d * 5, hy + 8], [x, hy + 11]], r[2]); p.line(x + d, hy + 8, x + d * 5, hy + 5, r[0]) }
  if (side) one(hx + 5, -1, t.skin); else { one(hx + 1, -1, t.skin); one(hx + 15, 1, [t.skin[0], t.skin[0], t.skin[1], t.skin[2], t.skin[3]]) }
}

/** The hats of the townsfolk. */
export function hatted(k: Kit, kind: Hat, r: Ramp) {
  const { p, s, t } = k, { hx, hy, side, back, turn } = s, cx = hx + 8, dome = (h: number, wide = 9) => p.poly([[cx - wide, hy + 3], [cx - wide + 0.5, hy - h * 0.4], [cx - wide * 0.6, hy - h], [cx + wide * 0.6, hy - h], [cx + wide - 0.5, hy - h * 0.4], [cx + wide, hy + 3]], globe(r, cx, hy + 1, wide, h + 3))
  switch (kind) {
    case 'cap':
      dome(4); p.rect(cx - 9, hy + 2, 18, 2, tube([r[0], r[0], r[1], r[2], r[3]], cx - 9, 18)); p.set(cx, hy - 5, r[3]); p.rect(cx - 1, hy - 5, 2, 1, r[3])
      if (!back) p.rect(side ? hx + 10 : cx - 6 + turn, hy + 4, side ? 10 : 12, 1, r[0]); if (!back) p.rect(side ? hx + 10 : cx - 6 + turn, hy + 3, side ? 10 : 12, 1, r[3]); break
    case 'brim':
      dome(5, 8); p.rect(cx - 8, hy, 16, 2, tube(t.trim, cx - 8, 16)); p.ellipse(cx, hy + 3, 14, 2.4, (x, y) => (y < hy + 2 ? r[3] : y < hy + 3 ? r[2] : x > cx + 5 ? r[0] : r[1])); break
    case 'feather':
      dome(4); p.poly([[cx - 10, hy + 1], [cx + 9, hy + 2], [cx + (side ? 12 : 9), hy + 4], [cx - 9, hy + 4]], tube([r[0], r[0], r[1], r[2], r[3]], cx - 10, 20))
      p.poly([[cx - 5, hy + 2], [cx - 12, hy - 9], [cx - 10, hy - 11], [cx - 5, hy - 6], [cx - 2, hy + 1]], (x, y) => ((x + y) % 4 === 0 ? hex('#cfc3a0') : hex('#f6eed6'))); p.line(cx - 4, hy + 1, cx - 10, hy - 9, hex('#b8a878')); p.rect(cx - 5, hy + 1, 2, 2, metal(hex('#dcaa3c'))[4]); break
    case 'scarf': {
      dome(3, 9); p.rect(cx - 9, hy + 3, 18, 1, r[1])
      if (back) p.poly([[cx - 9, hy + 3], [cx + 9, hy + 3], [cx + 6, hy + 14], [cx, hy + 18], [cx - 6, hy + 14]], globe(r, cx, hy + 7, 10, 11))
      else if (side) p.poly([[hx - 1, hy + 3], [hx + 8, hy + 3], [hx + 7, hy + 10], [hx + 11, hy + 15], [hx + 9, hy + 17], [hx + 1, hy + 14]], globe(r, hx + 4, hy + 8, 7, 9))
      else { p.rect(hx - 1, hy + 3, 3 + turn, 10, r[3]); p.rect(hx + 15, hy + 3, 2, 10, r[1]); p.poly([[hx, hy + 12], [hx + 4 + turn, hy + 15], [hx + 12 + turn, hy + 15], [hx + 16, hy + 12], [hx + 13, hy + 17], [hx + 3, hy + 17]], r[1]); p.rect(cx - 2 + turn, hy + 16, 4, 3, r[2]) }
      for (const [u, v] of [[-5, 0], [0, -1], [4, 1], [-2, 2]]) p.set(cx + u, hy + v, r[4])
      break
    }
    case 'hood': hood(k, r); break
    case 'helm': { const m = metal(hex('#aab2c0')); p.ellipse(cx, hy + 3, 9.5, 7, globe(m, cx, hy + 3, 9.5, 7, true)); for (let y = 4; y < 10; y++) p.rect(hx, hy + y, 16, 1, (x, v) => (v >= hy + 4 && !(back || (side && x < hx + 8)) ? null : m[1])); p.ellipse(cx, hy + 3.4, 12, 1.8, (x, y) => (y < hy + 3 ? m[4] : x > cx + 4 ? m[0] : m[1])); p.rect(cx - 1, hy - 5, 2, 6, m[3]); break }
  }
}

/** Paints somebody. struck leaves out the arm that strikes and what is in it, which is drawn by itself (characters.ts). */
export function figure(k: Kit, struck: boolean, far: boolean): Pen {
  const { p, c, s } = k, own = { ...plain, ...c.art }, strikes = far ? 'l' : 'r'
  const has = (a: Arm) => { if (!a.out && !(struck && a.who === strikes)) grip(k, a, a.who === strikes ? c.hold : c.also) }, bare = (a: Arm) => { if (!(struck && a.who === strikes)) own.arm(k, a) }, arm = (a: Arm) => { has(a); bare(a) }
  own.behind(k)
  const beside = s.side || s.half
  for (const a of s.arms) if (beside && !a.near && !a.over) arm(a)
  for (const l of s.legs) own.leg(k, l)
  own.skirt(k)
  own.trunk(k)
  for (const a of s.arms) if (!(beside && !a.near) && !a.over) arm(a)
  own.mantle(k)
  // What hangs from a hand hangs outside a cape.
  if (s.back) for (const a of s.arms) if (!a.over && heldOf(a.who === strikes ? c.hold : c.also)?.carry === 'low') has(a)
  // Whatever is held goes behind the head, also by an arm that is before it.
  for (const a of s.arms) if (a.over) has(a)
  // On tiptoe, seen from the side, the head looks the other way.
  if (s.turned) p.axis = s.hx + 8
  own.head(s.looks === s.back ? k : { ...k, s: { ...s, back: s.looks } })
  p.axis = null
  for (const a of s.arms) if (a.over) bare(a)
  p.outline()
  return p
}
