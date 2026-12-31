import { BOUND, CLICK, CROUCH, DRAG, GLIDE, KICK, KNEE, REEL, SAT, SLUMP, SPLIT, STAR, TIPTOE, TUCK, TWIRL } from '../legs.ts'
import type { Build, View } from './build.ts'
import type { Carry, Held } from './held.ts'
import type { Pt } from './pen.ts'

// Where every joint of somebody is, seen from one side in one pose. Hands and feet are given, and elbows and knees follow
// from them; so a new pose is a line in the tables below, and all that is worn goes along with it.

/** The size of a picture, and where in it somebody stands: the middle, and the ground under the feet. */
export const SPRITE_W = 56, SPRITE_H = 64, CX = 28, FOOT = 60
/** How many of its pixels go to one of a creature's of a person's size (bestiary.ts). */
export const FINE = 2
/** The part of a picture that somebody ordinary fills, without what sticks out of it: a staff, a horn, a wing. */
export const FRAME = { x: 8, y: 10, w: 40, h: 54 } as const

/** Which way a foot points: along the ground to the right, at the viewer, away from them, hanging, up on its heel, or its sole. */
export type Toe = 'right' | 'front' | 'back' | 'down' | 'up' | 'sole' | 'hidden'
export interface Leg { who: 'r' | 'l'; near: boolean; hip: Pt; knee: Pt; ankle: Pt; toe: Toe; /** On which side of the middle it is, from -1 to 1. */ o: number }
export interface Arm { who: 'r' | 'l'; near: boolean; shoulder: Pt; elbow: Pt; hand: Pt; o: number; /** Painted over the head and all that is worn. */ over: boolean; /** Held out to the viewer. */ out: boolean; /** Along what is held in it: from the hand to its far end. */ aim: Pt }

export interface Stance {
  view: View; step: number
  side: boolean; back: boolean; half: boolean
  /** Whether it is the back of the head that is seen. */
  looks: boolean
  /** Of the walk: 1 with the right leg forward, -1 with the left. */
  swing: number
  cx: number; foot: number; hip: number; top: number
  /** The left edge and the top of the head, which is 16 by 16, and whether it looks the other way. */
  hx: number; hy: number; turned: boolean
  /** How far the face and the chest are shifted to the right. */
  turn: number
  legs: Leg[]; arms: Arm[]
  /** Eyes screwed shut. */
  sore: boolean
  aloft: boolean; sat: boolean
  /** Half the width at the shoulders. */
  sw: number
}

const near = (step: number, pair: readonly [number, number]) => (step === pair[0] ? 1 : step === pair[1] ? -1 : 0)

/** The joint between two ends, with both bones so long: it gives to the side that is asked for. */
function joint(a: Pt, c: Pt, one: number, two: number, to: 1 | -1, most = 99): Pt {
  const dx = c[0] - a[0], dy = c[1] - a[1], d = Math.max(0.01, Math.hypot(dx, dy)), k = Math.min(d, one + two - 0.01)
  const on = (one * one - two * two + k * k) / (2 * k), off = Math.min(most, Math.sqrt(Math.max(0, one * one - on * on)))
  return [a[0] + (dx / d) * on + (dy / d) * off * to, a[1] + (dy / d) * on - (dx / d) * off * to]
}

/** far puts what is held in the hand away from the viewer; reach holds the free hand out. */
export function stance(c: Build, view: View, step: number, far: boolean, reach: boolean, carry: Held | null, also: Held | null): Stance {
  const side = view === 'side', back = view === 'back' || view === 'away', half = view === 'quarter' || view === 'away'
  const knee = near(step, KNEE), bound = near(step, BOUND), glide = near(step, GLIDE), tip = near(step, TIPTOE)
  const swing = step === 1 ? 1 : step === 3 ? -1 : knee || bound || glide || tip
  const crouch = step === CROUCH, sat = step === SAT, slump = step === SLUMP, low = step === DRAG || slump
  const aloft = step === TUCK || step === SPLIT || step === CLICK || step === REEL || step === STAR
  const long = c.short ? 8 : c.child ? 11 : 13, chest = c.short ? 12 : c.child ? 12 : 13
  const drop = crouch ? 4 : sat ? long - 5 : slump ? 3 : step === DRAG || glide ? 1 : 0
  const cx = CX, foot = FOOT, hip = foot - long + drop, bob = step === 1 || step === 3 ? 1 : 0, top = hip - chest + bob
  const wide = c.wide ?? 0, sw = (c.sex === 'f' ? 7 : c.child || c.short ? 7 : 8) + wide * 1.5
  // The right hand is on the left from in front, and on the right from behind; from the side it is the near one.
  const front = back ? -1 : 1, spread = side ? 0 : half ? 0.75 : 1
  const legs: Leg[] = [], arms: Arm[] = []

  // Feet: how far along, how high, and which way they point. From the side along is ahead, and else it is outward.
  type Foot = [along: number, up: number, toe: Toe]
  const lead = (fore: Foot, aft: Foot, right: boolean): Foot => (right === swing > 0 ? fore : aft)
  for (const who of ['l', 'r'] as const) {
    const right = who === 'r', o = (right ? -1 : 1) * front * spread, flat: Toe = back ? 'back' : 'front'
    let s: Foot = right ? [-1, 0, 'right'] : [1.5, 0, 'right'], f: Foot = [4 + wide, 0, flat]
    if (step === 1 || step === 3) { s = lead([6, 0, 'right'], [-6.5, 2, 'down'], right); f = lead([4 + wide, 2.5, flat], [4 + wide, 0, flat], right) }
    else if (step === TUCK) { s = right ? [-8, 7, 'down'] : [-6, 10, 'down']; f = [4, 7, back ? 'sole' : 'hidden'] }
    else if (step === SPLIT) { s = right ? [10, 6, 'up'] : [-10, 6, 'down']; f = [11, 4, back ? 'back' : 'front'] }
    else if (step === STAR) { s = right ? [10, 5, 'up'] : [-10, 5, 'down']; f = [11, 4, back ? 'back' : 'front'] }
    else if (step === REEL) { s = right ? [10, 6, 'up'] : [6, 3, 'up']; f = [9, 4, back ? 'back' : 'sole'] }
    else if (step === CLICK) { s = right ? [-9, 5, 'down'] : [-7, 8, 'down']; f = [o > 0 ? 11 : -6, o > 0 ? 7 : 4, 'down'] }
    else if (crouch) { s = right ? [-4, 0, 'right'] : [4, 0, 'right']; f = [6 + wide, 0, flat] }
    else if (knee) { s = lead([6, 8, 'right'], [-1.5, 0, 'right'], right); f = lead([4, 7, back ? 'sole' : 'front'], [4, 0, flat], right) }
    else if (bound) { s = lead([10, 5, 'up'], [-10, 6, 'down'], right); f = lead([7, 6, back ? 'sole' : 'front'], [4, 1, flat], right) }
    else if (step === DRAG) { s = right ? [1, 0, 'right'] : [-10, 1.5, 'down']; f = right ? [4, 0, flat] : [8, 1, flat] }
    else if (sat) { s = right ? [11, 1, 'up'] : [9, 2, 'up']; f = [7 + wide, 1, back ? 'hidden' : 'sole'] }
    else if (glide) { s = lead([8, 0, 'right'], [-8, 1, 'down'], right); f = lead([9, 1, flat], [4, 0, flat], right) }
    else if (slump) { s = right ? [4, 0, 'right'] : [-7, 0, 'right']; f = [6, 0, flat] }
    else if (tip) { s = lead([4, 5, 'down'], [-1, 1.5, 'down'], right); f = lead([4, 5, 'down'], [3.5, 1.5, 'down'], right) }
    else if (step === KICK) { s = right ? [-2, 0, 'right'] : [12, 11, 'up']; f = right ? [4, 0, flat] : [5, 6, back ? 'back' : 'sole'] }
    else if (step === TWIRL) { s = right ? [-1, 0, 'right'] : [-3, 6, 'down']; f = right ? [0, 0, flat] : [-1, 6, 'down'] }
    // Half turned, a foot goes partly along and partly aside.
    const apart = (half ? 0.8 : 1) * Math.sign(o), walks = !aloft && !sat
    const at: Pt = side ? [cx + s[0], foot - 3 - s[1]] : half ? [cx + f[0] * apart * (walks ? 0.9 : 0.35) + s[0] * (walks ? 0.55 : 0.85), foot - 3 - (s[1] * 0.75 + f[1] * 0.25)] : [cx + f[0] * apart, foot - 3 - f[1]]
    const hx = cx + (side ? (right ? -0.5 : 0.5) : o * (3.6 + wide)), hy = hip - 0.5
    const toe = half ? (s[2] === 'right' ? (back ? 'back' : 'right') : s[2]) : side ? s[2] : f[2], bone = long / 2 + 0.4
    legs.push({ who, near: right, o, hip: [hx, hy], ankle: at, toe, knee: side || half ? joint([hx, hy], at, bone, bone - 1.2, 1, half ? 4 : 99) : joint([hx, hy], at, bone, bone - 1.2, o > 0 ? 1 : -1, crouch || sat ? 5 : 2) })
  }

  // Hands: from the middle, or from the shoulder outward; and down from the top of the chest.
  const hold = far ? 'l' : 'r'
  for (const who of ['l', 'r'] as const) {
    const right = who === 'r', o = (right ? -1 : 1) * front * spread, has = who === hold ? carry : also, free = who !== hold
    const fwd = right ? -swing : swing, rest = chest + 0.5
    let h: Pt, over = false, out = false, posed = true
    if (reach && free) { over = view === 'front' || view === 'quarter'; out = over; h = side ? [14, 4] : view === 'quarter' ? (o > 0 ? [14, 6] : [-9, 9]) : view === 'front' ? [o * 9, 9] : view === 'away' ? (o > 0 ? [13, -3] : [-12, 0]) : [o * 10, -4] }
    else if (step === STAR) { over = true; h = side ? (right ? [11, -8] : [-11, -8]) : [o * (sw + 7) + (half ? 1 : 0), -8] }
    else if (glide) {
      const first = side ? (right ? glide < 0 : glide > 0) : o < 0 === glide > 0
      h = side ? (glide > 0 ? (right ? [-9, 7] : [13, 4]) : right ? [-12, 4] : [9, 8]) : first ? [o * (sw + 9), 4] : [o * (sw + 3), rest - 1]
      if (side) h = right === glide > 0 ? [13, 4] : [-9, 7]
    } else if (tip) { over = !back; h = side ? (right ? [9, 5] : [11, 6]) : back ? [o * (sw + 2), 5] : [o * 7 + (half ? 3 : 0), 5] }
    else if (step === KICK && free) { over = !back || !side; h = side ? [8, -9] : [o * 9 + (half ? 2 : 0), -9] }
    else if (step === TWIRL) h = side ? (right ? [4, 8] : [-4, 8]) : [o * (sw + 9), 4]
    else {
      posed = false
      if (side) h = aloft ? (right ? [-8, 6] : [10, 4]) : sat ? (right ? [-7, 11] : [-4, 11]) : low ? (right ? [4, rest + 1] : [8, rest]) : [(right ? 0.5 : 1.5) + fwd * (knee || bound ? 8 : 5.5), rest - Math.abs(fwd) * (knee || bound ? 4 : 1.5)]
      else {
        const x = aloft ? sw + 6 : sat ? sw + 5 : low ? sw + 1 : sw + 3.2 - Math.max(0, fwd), y = aloft ? 7 : sat ? 11 : low ? rest + 1 : rest - (fwd > 0 ? (knee || bound ? 5 : 2.5) : fwd < 0 ? 0.5 : 0)
        h = [o * x + (half ? fwd * 2.5 + (aloft ? 1 : 0) : 0), y]
      }
    }
    // Whoever carries something holds it as it has to be held, whatever the legs do.
    let aim: Pt = [side ? 0 : o * 0.2, 1]
    if (has && !(reach && free)) {
      const way = carried(has.carry, side, half, o, sw, fwd, aloft || !!bound, free)
      if (!posed) h = way.hand
      // With an arm flung out it points the same way out, and never in at the face.
      else if (side && has.carry === 'shoulder' && step !== STAR) h = tip ? [13, 9] : way.hand
      else if (side && has.carry !== 'low') h = [Math.max(h[0], step === STAR ? 12 : has.carry === 'pole' ? 17 : 13), h[1]]
      else if (!side && has.carry !== 'low' && (tip || glide)) h = [Math.sign(o) * Math.max(Math.abs(h[0]), sw + 8), 6]
      aim = has.carry !== 'low' && posed && (step === STAR || (!side && Math.abs(h[0]) > (has.carry === 'shoulder' ? 12.5 : 14))) ? [side ? (has.carry === 'pole' || has.carry === 'shoulder' ? 0.2 : 0.5) : Math.sign(o) * (has.carry === 'pole' || has.carry === 'shoulder' ? 0.05 : 0.3), -0.9] : side && tip && has.carry === 'shoulder' ? [0.2, -0.98] : way.aim
      // Long and broad things are held in a little, so that they don't leave the picture.
      if (posed && step === STAR && has.carry === 'pole') h = [h[0], -4]
      if (posed && !side && has.carry === 'shoulder') h = [Math.sign(h[0]) * Math.min(13, Math.abs(h[0])), h[1]]
      if (side && low && has.carry !== 'low') h = [h[0] + 2, h[1]]
      if (tip) over = false
      // Nothing goes into the ground.
      const deep = foot + 1 - top - h[1]
      if (has.carry === 'bow') h = [h[0], Math.min(h[1], foot + 3 - top - has.long)]
      else if (has.carry === 'low') h = [h[0], Math.min(h[1], h[1] + deep - has.long)]
      else if (aim[1] > 0) { const d = Math.max(0.05, Math.min(aim[1] / Math.hypot(...aim), deep / has.long)); aim = [Math.sign(aim[0]) * Math.sqrt(1 - d * d), d] }
    }
    const n = Math.hypot(aim[0], aim[1]), shoulder: Pt = side ? [cx - 0.5 + (right ? 0 : 1), top + 3] : [cx + o * sw * (half ? 1.1 : 1), top + 3], hand: Pt = [cx + h[0], top + h[1]], bone = chest / 2 + 0.2
    arms.push({ who, near: right, o, shoulder, hand, over, out, aim: [aim[0] / n, aim[1] / n], elbow: side ? joint(shoulder, hand, bone, bone, h[0] < -7 ? 1 : -1) : joint(shoulder, hand, bone, bone, o > 0 === h[1] > 2 ? 1 : -1, 3) })
  }

  const turned = !!tip && side, looks = !!tip && !side ? !back : back
  return {
    view, step, side, back, looks, half, swing, cx, foot, hip, top, turned, turn: half ? 2 : 0, legs, arms, sore: sat || step === REEL, aloft, sat, sw,
    hx: cx - 8 + (tip && side ? -2 : side || half ? 1 : 0) + (low && side ? 2 : 0), hy: top - 15 + (low ? 2 : 0),
  }
}

/** How a thing is carried: where the hand is, and which way the thing points. */
function carried(how: Carry, side: boolean, half: boolean, o: number, sw: number, fwd: number, up: boolean, free: boolean): { hand: Pt; aim: Pt } {
  const s = Math.sign(o) || 1, lift = up ? -3 : 0, sway = fwd * 1.5, ahead = half ? 1.5 : 0
  switch (how) {
    // Upright beside or before them, with its foot to the ground.
    case 'pole': return { hand: side ? [16 + Math.max(0, sway), 6 + lift] : [s * (sw + 6) + ahead, 7 + lift - Math.max(0, fwd)], aim: [side ? 0.05 : s * 0.05, -1] }
    // Up and away from the face.
    case 'blade': return { hand: side ? [6 + sway * 1.5, 12 + lift] : [s * (sw + 4) + ahead * (s > 0 ? 1 : 0), 12 + lift - Math.max(0, fwd)], aim: side ? [0.86, -0.5] : [s * 0.52, -0.85] }
    // Point down and forward.
    case 'point': return { hand: side ? [6 + sway * 1.5, 12 + lift] : [s * (sw + 4) + ahead * (s > 0 ? 1 : 0), 12 + lift - Math.max(0, fwd)], aim: side ? [0.88, 0.47] : [s * 0.55, 0.84] }
    // Over the shoulder.
    case 'shoulder': return { hand: side ? [6 + sway * 0.5, 7 + lift] : [s * Math.min(11, sw + 3), 9 + lift], aim: side ? [-0.66, -0.75] : [s * 0.3, -0.95] }
    case 'bow': return { hand: side ? [9 + sway, 10 + lift] : [s * (sw + 5) + ahead, 11 + lift - Math.max(0, fwd)], aim: side ? [0.36, -0.93] : [s * 0.2, -0.98] }
    // Hanging from the hand.
    case 'low': return { hand: side ? [(free ? -7 : 3) + fwd * 3.5, 13 + lift] : [s * (sw + 5) + ahead, 12 + lift - Math.max(0, fwd)], aim: [0, 1] }
  }
}
