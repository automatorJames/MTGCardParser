import type { Girth } from '../mobs.ts'
import { turnTo } from '../sim/types.ts'

// The one move of each robber, as numbers and shapes: what ground it strikes, and when. The simulation asks these shapes
// whether the player is touched, and the show (render/shows/night.ts) paints the very same ones, so that what is seen is
// what strikes.

/** A piece of the ground before (or round) a robber: a part of a ring, or a strip; far and near in tiles, from and to as angles off the way it faces. at is how far along that way its middle lies. */
export type Shape =
  | { kind: 'ring'; near: number; far: number; from: number; to: number; at?: number }
  | { kind: 'strip'; near: number; far: number; half: number }

const round = (far: number, near = 0, at = 0): Shape => ({ kind: 'ring', near, far, from: -Math.PI, to: Math.PI, at })

/** Whether a spot so far off is within a shape that is turned that way, or no further out of it than slack. */
export function covers(s: Shape, way: number, dx: number, dy: number, slack = 0): boolean {
  const c = Math.cos(way), n = Math.sin(way)
  if (s.kind === 'strip') { const on = dx * c + dy * n; return on > s.near - slack && on < s.far + slack && Math.abs(dy * c - dx * n) < s.half + slack }
  const x = dx - c * (s.at ?? 0), y = dy - n * (s.at ?? 0), d = Math.hypot(x, y)
  if (d < s.near - slack || d > s.far + slack) return false
  if (s.to - s.from > 6.28) return true
  const off = turnTo(way, Math.atan2(y, x)), give = slack / Math.max(0.3, d)
  return [off, off - Math.PI * 2, off + Math.PI * 2].some(o => o > s.from - give && o < s.to + give)
}

export interface Move {
  size: number
  /** How much of it a blow can touch: see Traits.girth. */
  girth: Girth
  /** How near it must be to begin, and how near it likes to come. */
  begins: [least: number, most: number]
  /** How long the blow lasts. */
  lasts: number
  /** What it strikes at a moment of the blow, from 0 to 1, or null; go is how far off its mark was, and matters only to who leaps at it. */
  strikes(t: number, go: number): Shape | null
  /** All the ground it is going to strike, which shows while it winds up. */
  ground(go: number): Shape
  /** How far off the ground the feet must be to be clear of it. Without this, no jump will do. */
  clear?: number
  /** Its body goes with the blow, so far in all; and what it strikes goes with its body. */
  goes?: number
  /** It leaps, that is, as far as its mark and a little further. */
  leaps?: boolean
  /** It would rather stand to one side of the player than above or below them. */
  beside?: boolean
  /** It sits the player down, and doesn't only push them. */
  heavy?: boolean
  /** It draws the player to it. */
  pulls?: boolean
  /** It holds them where they stand, for so many seconds. */
  roots?: number
  /** A blow puts it off, while from others who have begun it glances, and they can only be answered at the last moment. */
  frail?: boolean
  /** It goes round the player while it winds up, so far from them. */
  circles?: number
  /** How long it is dizzy when it has missed. */
  dizzy: number
  /** The color of what strikes. */
  tint: string
}

/** From when on, as a share of the winding up, it no longer turns after the player: what is dodged after that is dodged. */
export const SET = 0.62

export const MOVES: Record<string, Move> = {
  underwoods: {
    size: 0.92, girth: [0.75, 0.62, 3.1], begins: [0.9, 1.9], beside: true, heavy: true, lasts: 0.5, dizzy: 2, tint: '#ffcf8a',
    ground: () => ({ kind: 'strip', near: 0.2, far: 2.4, half: 0.45 }),
    strikes: t => (t < 0.2 ? null : { kind: 'strip', near: 0.2, far: 0.5 + 1.9 * Math.min(1, (t - 0.2) / 0.35), half: 0.45 }),
  },
  hush: {
    size: 0.9, girth: [0.5, 0.5, 2.9], begins: [0.8, 1.4], lasts: 0.45, dizzy: 1.7, clear: 0.22, tint: '#bfe9ff',
    ground: () => ({ kind: 'ring', near: 0.35, far: 1.8, from: -2.2, to: 2.2 }),
    strikes: t => (t > 0.85 ? null : { kind: 'ring', near: 0.35, far: 1.8, from: -2.2 + 4.4 * Math.max(0, t / 0.85 - 0.22), to: -2.2 + 4.4 * (t / 0.85) }),
  },
  dennis: {
    size: 0.9, girth: [0.5, 0.42, 3.3], begins: [0.6, 1.5], lasts: 1.25, dizzy: 2.1, tint: '#ffe0a0', goes: 0.9, heavy: true,
    // He wanders off a little as he spins.
    ground: () => round(2.2, 0, 0.45),
    strikes: t => (t > 0.94 ? null : round(1.75)),
  },
  fingers: {
    size: 1, girth: [0.65, 0.95, 2.1], begins: [2, 4], beside: true, lasts: 0.8, dizzy: 2.2, clear: 0.25, goes: 4.8, heavy: true, tint: '#d6e4ff',
    ground: () => ({ kind: 'strip', near: 0, far: 5.45, half: 0.62 }),
    strikes: () => round(0.62),
  },
  lapel: {
    size: 0.85, girth: [0.8, 0.6, 2.3], begins: [0.8, 1.6], lasts: 0.65, dizzy: 1.6, tint: '#e8b8f4',
    ground: () => ({ kind: 'ring', near: 0.2, far: 2, from: -0.75, to: 0.75 }),
    strikes: t => (t > 0.75 ? null : { kind: 'ring', near: 0.2, far: 0.6 + 1.4 * Math.min(1, t / 0.4), from: -0.75, to: 0.75 }),
  },
  dimity: {
    size: 0.95, girth: [1.35, 1.9, 3.2], begins: [0.6, 1.9], lasts: 0.6, dizzy: 2.4, clear: 0.2, heavy: true, tint: '#cbb2ff',
    ground: () => round(2.9),
    strikes: t => (t < 0.12 ? null : round(0.4 + 2.5 * ((t - 0.12) / 0.88), Math.max(0, 2.5 * ((t - 0.12) / 0.88) - 0.45))),
  },
  otherMoon: {
    size: 0.85, girth: [0.55, 0.45, 3.8], begins: [2.2, 4.2], beside: true, lasts: 0.6, dizzy: 1.9, pulls: true, tint: '#fff0a0',
    ground: () => ({ kind: 'strip', near: 0.4, far: 5, half: 0.28 }),
    strikes: t => (t > 0.6 ? null : { kind: 'strip', near: 0.4, far: 0.4 + 4.6 * (t / 0.6), half: 0.28 }),
  },
  crumpet: {
    size: 1, girth: [0.5, 0.95, 2.4], begins: [1.6, 3], beside: true, lasts: 0.62, dizzy: 1.9, leaps: true, heavy: true, tint: '#ffd0b0',
    ground: go => round(0.85, 0, go),
    strikes: t => (t < 0.87 ? null : round(0.85)),
  },
  overdue: {
    size: 0.92, girth: [0.7, 0.6, 2.9], begins: [1.2, 2.8], lasts: 0.5, dizzy: 1.6, roots: 1, frail: true, tint: '#ffc24a',
    ground: () => ({ kind: 'ring', near: 0.3, far: 3.5, from: -0.62, to: 0.62 }),
    strikes: t => (t > 0.4 ? null : { kind: 'ring', near: 0.3, far: 0.9 + 2.6 * (t / 0.4), from: -0.62, to: 0.62 }),
  },
  wick: {
    size: 1, girth: [0.45, 0.4, 2], begins: [0.6, 2.4], lasts: 0.4, dizzy: 1.5, circles: 1.25, tint: '#ffb04a',
    ground: () => round(1.2),
    strikes: t => (t > 0.6 ? null : round(0.4 + 0.8 * Math.min(1, t / 0.25))),
  },
}
