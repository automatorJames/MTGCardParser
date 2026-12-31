import { hex, type RGB } from '../pixels.ts'
import type { Build } from './build.ts'
import { along, globe, limb, metal, type Pen, type Pt, type Ramp, ramp } from './pen.ts'

// What people have in their hands. Each thing is told along its own line, from the hand to its far end, so that the same
// lines paint it at rest in any pose and at every angle of a blow.

/** How it is carried (stance.ts): upright with its foot to the ground, slanting up and away, point down, over the shoulder, as a bow is, or hanging from the hand. In no way does it come before the face. */
export type Carry = 'pole' | 'blade' | 'point' | 'shoulder' | 'bow' | 'low'
/** A point so far on from the hand and so far aside. */
export type Along = (on: number, aside?: number) => [number, number]
export interface Held {
  carry: Carry
  /** How far it reaches from the hand. */
  long: number
  /** tail is how far a pole goes on behind the hand, which is less in a blow; flip is 1 or -1, the side its edge is on. */
  paint(p: Pen, at: Along, how: { c: Build; tail: number; flip: 1 | -1; step: number }): void
}
export type Hold = keyof typeof HELD | Held

export const STEEL = metal(hex('#b9c4d6')), IRON = metal(hex('#7f8797')), GOLD = metal(hex('#dcaa3c')), SILVER = metal(hex('#ccd3e0')), BRASS = metal(hex('#b98a48')), WOOD = ramp(hex('#8a5f38')), DARKWOOD = ramp(hex('#54382a')), HIDE = ramp(hex('#6e4a32'))

/** A rod between two points of it. */
export const rod = (p: Pen, at: Along, from: number, to: number, wide: number, r: Ramp, aside = 0) => limb(p, at(from, aside), at(to, aside), wide, wide, r, false)
/** A flat shape by its corners, each so far on and so far aside. */
export const shape = (p: Pen, at: Along, pts: readonly Pt[], f: RGB) => p.poly(pts.map(([u, v]) => at(u, v)), f)
/** A knob, a pommel or an orb. */
export const knob = (p: Pen, at: Along, on: number, size: number, r: Ramp, aside = 0) => { const [x, y] = at(on, aside); p.ellipse(x, y, size, size, globe(r, x, y, size, size, true)) }
/** A blade: from so far to its point, so wide, one half in the light and one in the shade. */
export function blade(p: Pen, at: Along, from: number, to: number, wide: number, r: Ramp, tip = 4) {
  const w = wide / 2
  shape(p, at, [[from, -w], [to - tip, -w], [to, 0], [to - tip, w], [from, w]], r[2])
  shape(p, at, [[from, 0], [to - tip, 0], [to, 0], [to - tip, -w], [from, -w]], r[4])
  limb(p, at(from), at(to - tip), 0.9, 0.9, [r[1], r[1], r[1], r[1], r[1]], false)
}

export const HELD = {
  sword: {
    carry: 'blade', long: 18,
    paint(p, at, { c }) { const t = metal(c.trim); blade(p, at, 2, 18, 3, STEEL); rod(p, at, -3, 1, 2, HIDE); limb(p, at(2, -3), at(2, 3), 2, 2, t, false); knob(p, at, -4, 1.5, t) },
  },
  staff: {
    carry: 'pole', long: 25,
    paint(p, at, { c, tail }) { const t = metal(c.trim); rod(p, at, -tail, 20, 2.2, WOOD); knob(p, at, 23, 3.2, t); rod(p, at, 18, 20, 3.4, HIDE) },
  },
  trident: {
    carry: 'pole', long: 28,
    paint(p, at, { tail }) {
      rod(p, at, -tail, 18, 2.2, WOOD); limb(p, at(19, -4), at(19, 4), 2, 2, BRASS, false)
      for (const v of [-4, 0, 4]) { rod(p, at, 19, v ? 25 : 27, 1.8, STEEL, v); shape(p, at, [[v ? 24 : 26, v - 1.6], [v ? 28 : 30, v], [v ? 24 : 26, v + 1.6]], STEEL[4]) }
    },
  },
  cane: { carry: 'low', long: 14, paint(p, at) { rod(p, at, -2, 12, 2, WOOD); limb(p, at(-2, -2), at(-2, 1), 2, 2, WOOD, false) } },
  basket: {
    carry: 'low', long: 10,
    paint(p, at) {
      const [x, y] = at(5), wick = ramp(hex('#a9743c'))
      p.ellipse(x - 2, y - 1, 2.6, 2.4, globe(ramp(hex('#e8b060')), x - 2, y - 1, 2.6, 2.4)); p.ellipse(x + 2.4, y - 1, 2.2, 2.2, globe(ramp(hex('#d8443a')), x + 2.4, y - 1, 2.2, 2.2, true))
      p.poly([[x - 5, y], [x + 5, y], [x + 4, y + 6], [x - 4, y + 6]], (u, v) => wick[(u + (v >> 1)) % 2 ? 2 : u < x - 2 ? 3 : 1]); p.rect(x - 5, y, 10, 1, wick[3])
      limb(p, [x - 4.5, y], [x - 2, y - 5], 1, 1, wick, false); limb(p, [x + 4.5, y], [x + 2, y - 5], 1, 1, wick, false)
    },
  },
  club: {
    carry: 'blade', long: 16,
    paint(p, at) { limb(p, at(-3), at(7), 2, 2.6, WOOD, false); limb(p, at(7), at(14), 4, 6, DARKWOOD, false); for (const [u, v] of [[9, -2.6], [12, 2.6], [15, -1]]) { const [x, y] = at(u, v); p.rect(x - 0.5, y - 0.5, 1, 1, STEEL[4]) } },
  },
  bow: {
    carry: 'bow', long: 15,
    paint(p, at, { flip }) {
      const f = flip, arc: Pt[] = [[14, -2 * f], [9, 2.4 * f], [3, 3.2 * f], [0, 1.4 * f], [-3, 3.2 * f], [-9, 2.4 * f], [-14, -2 * f]]
      limb(p, at(14, -2 * f), at(-14, -2 * f), 0.8, 0.8, ramp(hex('#e8e0cc')), false)
      arc.slice(1).forEach((b, i) => limb(p, at(...arc[i]), at(...b), 1.8, 1.8, WOOD, false)); rod(p, at, -3, 3, 2.6, HIDE, 1.8 * f)
    },
  },
} satisfies Record<string, Held>

export const heldOf = (h: Hold | undefined): Held | null => (h === undefined ? null : typeof h === 'string' ? HELD[h] : h)
/** The line of something held at a point. Rods look best on whole pixels. */
export const lineOf = (hand: Pt, aim: Pt): Along => along(Math.round(hand[0]), Math.round(hand[1]), aim[0], aim[1])
