import { WALK } from './world/sim.ts'

// The player's footsteps: when each foot comes down, which is when it is heard and seen to. Left to themselves they go by
// the ground covered. Given a beat they fall on it, and it is the length of the stride that gives.

/** How much ground a step covers when there is no beat. */
const STRIDE = 0.8
/** How many steps a second suit a full walk to a beat; the beat is halved or doubled to come near it. */
const LIVELY = 3.5
/** How soon a step is spoken for, so that it can be heard at the very moment and not a frame late. */
const AHEAD = 0.035

/** The beat now: how many half beats have gone by, and how many there are a second. */
export interface Pulse { halves: number; rate: number }
/** A step to be heard: in how many seconds, and whether it falls on the beat itself. */
export interface Footfall { wait: number; strong: boolean }

export class Feet {
  /** How many steps have been taken; at a whole number a foot comes down. */
  steps = 0
  /** Whether a foot came down just now, and what is to be heard of the next one. */
  fell = false
  heard: Footfall | null = null
  private walking = false
  private flew = false
  private told = 0
  private per = 1
  private was: number | null = null

  /** The legs as they are drawn: 0 and 2 together, 1 and 3 apart. */
  get frame(): number { return !this.walking ? 0 : this.steps % 1 < 0.55 ? 1 + (Math.floor(this.steps) % 2) * 2 : 0 }

  step(dt: number, speed: number, grounded: boolean, pulse: Pulse | null) {
    this.fell = false
    this.heard = null
    const half = pulse?.halves ?? null, passed = half !== null && this.was !== null ? half - this.was : 0
    this.was = half
    if (!grounded || speed < 0.25) { this.walking = false; this.flew = !grounded; return }
    if (!this.walking) {
      // The first foot goes down at once, whatever the beat is doing. One come down from a jump has been heard already.
      this.walking = this.fell = true
      this.steps = Math.floor(this.steps) + 1
      this.told = this.steps
      if (!this.flew) this.heard = { wait: 0, strong: true }
      this.flew = false
      return
    }
    let on = (speed * dt) / STRIDE, due: ((step: number) => number) | null = null
    if (pulse) {
      this.pace(pulse.rate, Math.max(0.4, Math.min(1, speed / WALK)))
      // Then they fall in with it, over a step or two.
      const usual = pulse.rate * this.per * dt, off = pulse.halves * this.per - this.steps, lag = off - Math.round(off)
      // Once they are nearly in step, what is heard keeps to the beat itself, and not to where the leg has got to.
      if (Math.abs(lag) < 0.2) due = (steps: number) => (steps + Math.round(off) - pulse.halves * this.per) / (pulse.rate * this.per)
      on = Math.max(usual * 0.4, Math.min(usual * 1.8, passed * this.per + (lag - passed * this.per) * (1 - Math.exp(-7 * dt))))
    }
    const before = Math.floor(this.steps)
    this.steps += on
    this.fell = Math.floor(this.steps) > before
    const next = Math.floor(this.steps) + 1, wait = due ? Math.max(0, due(next)) : ((next - this.steps) * dt) / Math.max(1e-6, on)
    if (this.fell && this.told < next - 1) this.tell(next - 1, due ? Math.max(0, due(next - 1)) : 0, pulse)
    else if (this.told < next && wait < AHEAD) this.tell(next, wait, pulse)
  }

  private tell(n: number, wait: number, pulse: Pulse | null) {
    this.told = n
    this.heard = { wait, strong: pulse ? Math.round(pulse.halves + wait * pulse.rate) % 2 === 0 : n % 2 === 0 }
  }

  /** Takes a step to every beat, every half or every quarter, whichever suits the speed, and is slow to change its mind. */
  private pace(rate: number, speed: number) {
    const off = (per: number) => Math.abs(Math.log2((rate * per) / (LIVELY * speed)))
    for (const per of [0.5, 1, 2]) if (off(per) < off(this.per) - 0.15) this.per = per
  }
}
