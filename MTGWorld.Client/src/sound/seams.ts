import type { PieceName } from './pieces.ts'
import { LANDS } from './score.ts'

// Which piece is heard, and how one gives way to the next: slowly as the player crosses from land to land, and at once where
// they go through a door, sit down to something, or are made to.

/** A new land has to be most of what is about the player, and for so long, before its music takes over; so walking along a seam, or cutting a corner, changes nothing. */
const MOST = 0.6, DWELL = 0.9
/** How many seconds a track takes to die away, and to come up. */
const FALL = 4, RISE = 5
/** The next begins once the last is down to this: soft enough that the two are never a muddle, loud enough that there is no gap. */
const MEET = 0.5

export class Seams {
  /** How far up each piece is that can be heard at all, from 0 to 1. */
  readonly levels = new Map<PieceName, number>()
  /** The one that is on, or coming up. */
  piece: PieceName | null = null
  /** Whether it came on at once, with nothing but the speaker's own quick slide between it and the last (Sound.mix). */
  cut = false
  private next: PieceName | null = null
  private held = 0

  /** Takes a step with so much of each land about the player, or where there is a piece of its own. */
  step(dt: number, lands: readonly number[], own?: PieceName) {
    this.choose(dt, lands, own)
    if (!this.piece) return
    if (this.cut) { this.levels.clear(); this.levels.set(this.piece, 1); return }
    let others = 0
    for (const [t, l] of this.levels) {
      if (t === this.piece) continue
      const left = l - dt / FALL
      if (left > 0) { this.levels.set(t, left); others = Math.max(others, left) } else this.levels.delete(t)
    }
    const now = this.levels.get(this.piece) ?? 0
    if (now > 0 || others <= MEET) this.levels.set(this.piece, Math.min(1, now + dt / RISE))
  }

  private turn(to: PieceName, cut: boolean) {
    // The first of all comes up gently.
    this.cut = cut && this.piece !== null
    this.piece = to
    this.held = 0
  }

  private choose(dt: number, lands: readonly number[], own?: PieceName) {
    if (own) { if (own !== this.piece) this.turn(own, true); return }
    let most = 0
    for (let i = 1; i < lands.length; i++) if (lands[i] > lands[most]) most = i
    const there = LANDS[most]
    // Out of a door there is nothing to wait for.
    if (!this.piece || !(LANDS as readonly PieceName[]).includes(this.piece)) { this.turn(there, true); return }
    if (there === this.piece || lands[most] < MOST) { this.held = 0; return }
    if (there !== this.next) { this.next = there; this.held = 0 }
    if ((this.held += dt) >= DWELL) this.turn(there, false)
  }
}

/** How loud a track is at a level. Two that cross on straight lines leave a hole between them; on this curve they don't. */
export const loudness = (level: number): number => Math.sin((level * Math.PI) / 2)
