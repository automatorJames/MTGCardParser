import { LANDS, type TrackName } from './score.ts'

// Which track is heard, and how one gives way to the next as the player crosses from land to land.

/** A new land has to be most of what is about the player, and for so long, before its music takes over; so walking along a seam, or cutting a corner, changes nothing. */
const MOST = 0.6, DWELL = 0.9
/** How many seconds a track takes to die away, and to come up. */
const FALL = 4, RISE = 5
/** The next begins once the last is down to this: soft enough that the two are never a muddle, loud enough that there is no gap. */
const MEET = 0.5

export class Seams {
  /** How far up each track is that can be heard at all, from 0 to 1. */
  readonly levels = new Map<TrackName, number>()
  private track: TrackName | null = null
  private next: TrackName | null = null
  private held = 0

  /** Takes a step with so much of each land about the player, or within a place that has a track of its own. */
  step(dt: number, lands: readonly number[], own?: TrackName) {
    this.choose(dt, lands, own)
    let others = 0
    for (const [t, l] of this.levels) {
      if (t === this.track) continue
      const left = l - dt / FALL
      if (left > 0) { this.levels.set(t, left); others = Math.max(others, left) } else this.levels.delete(t)
    }
    if (!this.track) return
    const now = this.levels.get(this.track) ?? 0
    if (now > 0 || others <= MEET) this.levels.set(this.track, Math.min(1, now + dt / RISE))
  }

  private choose(dt: number, lands: readonly number[], own?: TrackName) {
    if (own) { this.track = own; this.held = 0; return }
    let most = 0
    for (let i = 1; i < lands.length; i++) if (lands[i] > lands[most]) most = i
    const there = LANDS[most]
    // Out of a door there is nothing to wait for.
    if (!this.track || !LANDS.includes(this.track)) { this.track = there; return }
    if (there === this.track || lands[most] < MOST) { this.held = 0; return }
    if (there !== this.next) { this.next = there; this.held = 0 }
    if ((this.held += dt) >= DWELL) { this.track = there; this.held = 0 }
  }
}

/** How loud a track is at a level. Two that cross on straight lines leave a hole between them; on this curve they don't. */
export const loudness = (level: number): number => Math.sin((level * Math.PI) / 2)
